using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Extensions.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Mauren.Web;

/// <summary>
/// Keeps ASP.NET Core Blazor Server type and delegate caches synchronized with dynamically
/// loaded and unloaded plugin <see cref="System.Runtime.Loader.AssemblyLoadContext"/> instances.
/// </summary>
/// <remarks>
/// <para>
/// ASP.NET Core's internal <c>RootTypeCache</c> and <c>ComponentParametersTypeCache</c> singletons
/// cache <c>(AssemblyName, TypeName) -&gt; Type</c> mappings and resolve misses by linearly scanning
/// <see cref="AppDomain.GetAssemblies"/>. Without synchronization:
/// </para>
/// <list type="bullet">
///   <item>Cached plugin <see cref="Type"/> references pin collectible plugin load contexts in memory.</item>
///   <item>Reloading a plugin resolves stale <see cref="Type"/> instances from the previously unloaded load context, causing circuit activation to fail during property injection.</item>
/// </list>
/// <para>
/// This handler pre-seeds active plugin types on load and evicts plugin entries from
/// <c>RootTypeCache</c>, <c>ComponentParametersTypeCache</c>, <c>EventArgsTypeCache</c>, and
/// <c>BindConverter.FormatterDelegateCache</c> on unload.
/// </para>
/// </remarks>
/// <typeparam name="TContract">The plugin contract type managed by <see cref="IPluginLoader{TContract}"/>.</typeparam>
internal sealed class PluginBlazorCacheSynchronizer<TContract> : IPluginLifecycleHandler<TContract>, IDisposable
{
    private const BindingFlags PrivateInstanceFlags = BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags PrivateStaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags KeyConstructorFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Assembly ComponentsServerAssembly = typeof(CircuitOptions).Assembly;
    private static readonly Assembly ComponentsAssembly = typeof(ComponentBase).Assembly;

    private static readonly TypeCacheAccessor? RootTypeCacheAccessor = TypeCacheAccessor.TryCreate(
        ComponentsServerAssembly,
        "Microsoft.AspNetCore.Components.RootTypeCache",
        "_typeToKeyLookUp",
        "Key");

    private static readonly TypeCacheAccessor? ComponentParametersTypeCacheAccessor = TypeCacheAccessor.TryCreate(
        ComponentsServerAssembly,
        "Microsoft.AspNetCore.Components.ComponentParametersTypeCache",
        "_typeToKeyLookUp",
        "Key");

    private static readonly FieldInfo? EventArgsTypeCacheField = ComponentsAssembly
        .GetType("Microsoft.AspNetCore.Components.RenderTree.EventArgsTypeCache", throwOnError: false)
        ?.GetField("Cache", PrivateStaticFlags);

    private static readonly FieldInfo? FormatterDelegateCacheField = ComponentsAssembly
        .GetType("Microsoft.AspNetCore.Components.BindConverter+FormatterDelegateCache", throwOnError: false)
        ?.GetField("_cache", PrivateStaticFlags);

    private readonly IPluginLoader<TContract> _pluginLoader;
    private readonly ILogger<PluginBlazorCacheSynchronizer<TContract>> _logger;
    private readonly Object? _rootTypeCacheInstance;
    private readonly Object? _componentParametersTypeCacheInstance;
    private readonly Lock _syncLock = new();
    private IDisposable? _subscription;
    private Boolean _disposed;

    /// <summary>
    /// Initializes a new instance of <see cref="PluginBlazorCacheSynchronizer{TContract}"/>.
    /// </summary>
    /// <param name="serviceProvider">The root host <see cref="IServiceProvider"/>.</param>
    /// <param name="pluginLoader">The plugin loader whose lifecycle events are observed.</param>
    /// <param name="logger">The logger instance.</param>
    public PluginBlazorCacheSynchronizer(
        IServiceProvider serviceProvider,
        IPluginLoader<TContract> pluginLoader,
        ILogger<PluginBlazorCacheSynchronizer<TContract>> logger)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(pluginLoader);
        ArgumentNullException.ThrowIfNull(logger);

        _pluginLoader = pluginLoader;
        _logger = logger;
        _rootTypeCacheInstance = RootTypeCacheAccessor is not null
            ? serviceProvider.GetService(RootTypeCacheAccessor.CacheType)
            : null;
        _componentParametersTypeCacheInstance = ComponentParametersTypeCacheAccessor is not null
            ? serviceProvider.GetService(ComponentParametersTypeCacheAccessor.CacheType)
            : null;
    }

    /// <summary>
    /// Subscribes to plugin lifecycle events and synchronizes any plugins that were already loaded.
    /// </summary>
    public void Start()
    {
        using (_syncLock.EnterScope())
        {
            if (_disposed || _subscription is not null)
            {
                return;
            }

            _subscription = _pluginLoader.Subscribe(this);

            foreach (IPluginContext<TContract> pluginContext in _pluginLoader.Plugins)
            {
                if (_pluginLoader.TryGetPlugin(pluginContext.Id, out IPluginContext<TContract>? current) &&
                    ReferenceEquals(current, pluginContext))
                {
                    SeedPluginTypesLocked(pluginContext.Context.Assemblies);
                }
            }
        }
    }

    /// <inheritdoc/>
    ValueTask IPluginLifecycleHandler<TContract>.OnLoadedAsync(
        IPluginContext<TContract> pluginContext,
        CancellationToken cancellationToken)
    {
        using (_syncLock.EnterScope())
        {
            if (!_disposed)
            {
                SeedPluginTypesLocked(pluginContext.Context.Assemblies);
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    ValueTask IPluginLifecycleHandler<TContract>.OnUnloadingAsync(
        IPluginContext<TContract> pluginContext,
        CancellationToken cancellationToken)
    {
        using (_syncLock.EnterScope())
        {
            if (!_disposed)
            {
                EvictPluginTypesLocked(pluginContext.Context.Assemblies);
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        IDisposable? subscription;
        using (_syncLock.EnterScope())
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            subscription = _subscription;
            _subscription = null;
        }

        subscription?.Dispose();
    }

    /// <summary>
    /// Pre-seeds active plugin component and parameter types into Blazor Server's type caches so
    /// newly loaded assemblies always take precedence over unloading load contexts in
    /// <see cref="AppDomain.GetAssemblies"/>.
    /// </summary>
    private void SeedPluginTypesLocked(IEnumerable<Assembly> assemblies)
    {
        HashSet<Assembly> pluginAssemblies = [.. assemblies];
        if (pluginAssemblies.Count == 0)
        {
            return;
        }

        IDictionary? rootTypeDictionary = RootTypeCacheAccessor?.GetDictionary(_rootTypeCacheInstance);
        IDictionary? parameterTypeDictionary = ComponentParametersTypeCacheAccessor?.GetDictionary(_componentParametersTypeCacheInstance);

        if (rootTypeDictionary is null && parameterTypeDictionary is null)
        {
            return;
        }

        Int32 seededComponents = 0;
        Int32 seededParameterTypes = 0;

        foreach (Assembly assembly in pluginAssemblies)
        {
            String? assemblyName = assembly.GetName().Name;
            if (String.IsNullOrWhiteSpace(assemblyName))
            {
                continue;
            }

            foreach (Type type in GetLoadableTypes(assembly))
            {
                if (type.IsInterface || type.IsAbstract || String.IsNullOrEmpty(type.FullName))
                {
                    continue;
                }

                if (!typeof(IComponent).IsAssignableFrom(type))
                {
                    continue;
                }

                if (rootTypeDictionary is not null && RootTypeCacheAccessor is not null)
                {
                    Object key = RootTypeCacheAccessor.CreateKey(assemblyName, type.FullName);
                    rootTypeDictionary[key] = type;
                    seededComponents++;
                }

                if (parameterTypeDictionary is not null && ComponentParametersTypeCacheAccessor is not null)
                {
                    seededParameterTypes += SeedComponentParameterTypes(
                        type,
                        pluginAssemblies,
                        parameterTypeDictionary,
                        ComponentParametersTypeCacheAccessor);
                }
            }
        }

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug(
                "Synchronized Blazor Server type caches for plugin load: seeded {ComponentCount} component type(s) and {ParameterTypeCount} parameter type(s).",
                seededComponents,
                seededParameterTypes);
        }
    }

    /// <summary>
    /// Evicts entries belonging to <paramref name="assemblies"/> from Blazor Server and Blazor
    /// rendering caches so collectible load contexts can be garbage-collected.
    /// </summary>
    private void EvictPluginTypesLocked(IEnumerable<Assembly> assemblies)
    {
        HashSet<Assembly> unloadedAssemblies = [.. assemblies];
        if (unloadedAssemblies.Count == 0)
        {
            return;
        }

        Int32 evictedRootTypes = EvictTypeValueDictionary(
            RootTypeCacheAccessor?.GetDictionary(_rootTypeCacheInstance),
            unloadedAssemblies);

        Int32 evictedParamTypes = EvictTypeValueDictionary(
            ComponentParametersTypeCacheAccessor?.GetDictionary(_componentParametersTypeCacheInstance),
            unloadedAssemblies);

        Int32 evictedEventArgs = EvictEventArgsTypeCache(unloadedAssemblies);
        Int32 evictedFormatters = EvictFormatterDelegateCache(unloadedAssemblies);

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug(
                "Evicted Blazor caches for plugin unload: RootTypeCache={RootTypes}, ComponentParametersTypeCache={ParamTypes}, EventArgsTypeCache={EventArgs}, FormatterDelegateCache={Formatters}.",
                evictedRootTypes,
                evictedParamTypes,
                evictedEventArgs,
                evictedFormatters);
        }
    }

    private static Int32 SeedComponentParameterTypes(
        Type componentType,
        HashSet<Assembly> pluginAssemblies,
        IDictionary parameterTypeDictionary,
        TypeCacheAccessor accessor)
    {
        Int32 count = 0;

        foreach (PropertyInfo property in componentType.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<ParameterAttribute>(inherit: true) is null)
            {
                continue;
            }

            Type parameterType = property.PropertyType;
            if (!pluginAssemblies.Contains(parameterType.Assembly) || String.IsNullOrEmpty(parameterType.FullName))
            {
                continue;
            }

            String? parameterAssemblyName = parameterType.Assembly.GetName().Name;
            if (String.IsNullOrWhiteSpace(parameterAssemblyName))
            {
                continue;
            }

            Object key = accessor.CreateKey(parameterAssemblyName, parameterType.FullName);
            parameterTypeDictionary[key] = parameterType;
            count++;
        }

        return count;
    }

    private static Int32 EvictTypeValueDictionary(IDictionary? dictionary, HashSet<Assembly> unloadedAssemblies)
    {
        if (dictionary is null || dictionary.Count == 0)
        {
            return 0;
        }

        List<Object>? keysToRemove = null;
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Value is Type cachedType && ReferencesAnyAssembly(cachedType, unloadedAssemblies))
            {
                keysToRemove ??= [];
                keysToRemove.Add(entry.Key);
            }
        }

        if (keysToRemove is null)
        {
            return 0;
        }

        foreach (Object key in keysToRemove)
        {
            dictionary.Remove(key);
        }

        return keysToRemove.Count;
    }

    private static Int32 EvictEventArgsTypeCache(HashSet<Assembly> unloadedAssemblies)
    {
        if (EventArgsTypeCacheField?.GetValue(null) is not IDictionary dictionary || dictionary.Count == 0)
        {
            return 0;
        }

        List<Object>? keysToRemove = null;
        foreach (DictionaryEntry entry in dictionary)
        {
            Boolean keyMatches = entry.Key is MethodInfo method &&
                method.DeclaringType is { } declaringType &&
                ReferencesAnyAssembly(declaringType, unloadedAssemblies);

            Boolean valueMatches = entry.Value is Type valueType &&
                ReferencesAnyAssembly(valueType, unloadedAssemblies);

            if (keyMatches || valueMatches)
            {
                keysToRemove ??= [];
                keysToRemove.Add(entry.Key);
            }
        }

        if (keysToRemove is null)
        {
            return 0;
        }

        foreach (Object key in keysToRemove)
        {
            dictionary.Remove(key);
        }

        return keysToRemove.Count;
    }

    private static Int32 EvictFormatterDelegateCache(HashSet<Assembly> unloadedAssemblies)
    {
        if (FormatterDelegateCacheField?.GetValue(null) is not IDictionary dictionary || dictionary.Count == 0)
        {
            return 0;
        }

        List<Object>? keysToRemove = null;
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key is Type cachedType && ReferencesAnyAssembly(cachedType, unloadedAssemblies))
            {
                keysToRemove ??= [];
                keysToRemove.Add(entry.Key);
            }
        }

        if (keysToRemove is null)
        {
            return 0;
        }

        foreach (Object key in keysToRemove)
        {
            dictionary.Remove(key);
        }

        return keysToRemove.Count;
    }

    private static Boolean ReferencesAnyAssembly(Type type, HashSet<Assembly> unloadedAssemblies)
    {
        if (unloadedAssemblies.Contains(type.Assembly))
        {
            return true;
        }

        if (type.HasElementType && type.GetElementType() is { } elementType &&
            ReferencesAnyAssembly(elementType, unloadedAssemblies))
        {
            return true;
        }

        if (type.IsGenericType)
        {
            foreach (Type genericArgument in type.GetGenericArguments())
            {
                if (ReferencesAnyAssembly(genericArgument, unloadedAssemblies))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            List<Type> loadable = [];
            foreach (Type? type in exception.Types)
            {
                if (type is not null)
                {
                    loadable.Add(type);
                }
            }

            return loadable;
        }
    }

    private sealed class TypeCacheAccessor
    {
        private readonly FieldInfo _dictionaryField;
        private readonly ConstructorInfo _keyConstructor;

        private TypeCacheAccessor(Type cacheType, FieldInfo dictionaryField, ConstructorInfo keyConstructor)
        {
            CacheType = cacheType;
            _dictionaryField = dictionaryField;
            _keyConstructor = keyConstructor;
        }

        public Type CacheType { get; }

        public static TypeCacheAccessor? TryCreate(
            Assembly assembly,
            String cacheTypeName,
            String dictionaryFieldName,
            String nestedKeyTypeName)
        {
            Type? cacheType = assembly.GetType(cacheTypeName, throwOnError: false);
            if (cacheType is null)
            {
                return null;
            }

            FieldInfo? dictionaryField = cacheType.GetField(dictionaryFieldName, PrivateInstanceFlags);
            Type? keyType = cacheType.GetNestedType(nestedKeyTypeName, BindingFlags.Public | BindingFlags.NonPublic);
            ConstructorInfo? keyConstructor = keyType?.GetConstructor(
                KeyConstructorFlags,
                binder: null,
                [typeof(String), typeof(String)],
                modifiers: null);

            if (dictionaryField is null || keyConstructor is null)
            {
                return null;
            }

            return new TypeCacheAccessor(cacheType, dictionaryField, keyConstructor);
        }

        public IDictionary? GetDictionary(Object? cacheInstance)
        {
            if (cacheInstance is null)
            {
                return null;
            }

            return _dictionaryField.GetValue(cacheInstance) as IDictionary;
        }

        public Object CreateKey(String assemblyName, String typeName) =>
            _keyConstructor.Invoke([assemblyName, typeName]);
    }
}

/// <summary>
/// Extension methods for registering and activating <see cref="PluginBlazorCacheSynchronizer{TContract}"/>.
/// </summary>
internal static class PluginBlazorCacheSynchronizerExtensions
{
    /// <summary>
    /// Registers <see cref="PluginBlazorCacheSynchronizer{TContract}"/> in the service collection.
    /// </summary>
    /// <typeparam name="TContract">The plugin contract type.</typeparam>
    /// <param name="services">The service collection to register into.</param>
    /// <returns>The provided <paramref name="services"/> instance for chaining.</returns>
    public static IServiceCollection AddPluginBlazorCacheSynchronizer<TContract>(this IServiceCollection services)
    {
        services.TryAddSingleton<PluginBlazorCacheSynchronizer<TContract>>();
        return services;
    }

    /// <summary>
    /// Activates <see cref="PluginBlazorCacheSynchronizer{TContract}"/> so Blazor Server type caches
    /// stay synchronized with plugin load and unload events before background plugin loading begins.
    /// </summary>
    /// <typeparam name="TContract">The plugin contract type.</typeparam>
    /// <param name="application">The application builder.</param>
    /// <returns>The provided <paramref name="application"/> instance for chaining.</returns>
    public static IApplicationBuilder UsePluginBlazorCacheSynchronizer<TContract>(this IApplicationBuilder application)
    {
        application.ApplicationServices
            .GetRequiredService<PluginBlazorCacheSynchronizer<TContract>>()
            .Start();
        return application;
    }
}
