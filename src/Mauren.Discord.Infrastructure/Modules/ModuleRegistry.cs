using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Discord.Interactions;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Thread-safe in-memory registry tracking loaded Discord interaction modules, their declaring types, and their owning plugin service providers.
/// </summary>
internal sealed class ModuleRegistry : IModuleRegistry
{
    /// <summary>
    /// Maps plugin identifiers to the list of interaction modules registered on their behalf.
    /// </summary>
    private readonly ConcurrentDictionary<String, IList<ModuleInfo>> _registry;

    /// <summary>
    /// Maps registered interaction modules to their owning plugin <see cref="IServiceProvider"/>.
    /// </summary>
    private readonly ConcurrentDictionary<ModuleInfo, IServiceProvider> _providers;

    /// <summary>
    /// Maps registered interaction modules to their declaring CLR <see cref="Type"/>.
    /// </summary>
    private readonly ConcurrentDictionary<ModuleInfo, Type> _moduleTypes;

    /// <summary>
    /// Initializes a new instance of <see cref="ModuleRegistry"/>.
    /// </summary>
    public ModuleRegistry()
    {
        _registry = new ConcurrentDictionary<String, IList<ModuleInfo>>();
        _providers = new ConcurrentDictionary<ModuleInfo, IServiceProvider>();
        _moduleTypes = new ConcurrentDictionary<ModuleInfo, Type>();
    }

    /// <inheritdoc/>
    void IModuleRegistry.TrackModule(ModuleInfo moduleInfo, IServiceProvider serviceProvider, Type moduleType)
    {
        // Add the plugin context's service provider to the provider registry
        _providers.TryAdd(moduleInfo, serviceProvider);
        // Add the plugin context's type to the module types registry
        _moduleTypes.TryAdd(moduleInfo, moduleType);
    }

    /// <inheritdoc/>
    void IModuleRegistry.UntrackModule(ModuleInfo moduleInfo)
    {
        // Remove the plugin context's service provider from the provider registry
        _providers.TryRemove(moduleInfo, out IServiceProvider? _);
        // Remove the plugin context's type from the module types registry
        _moduleTypes.TryRemove(moduleInfo, out Type? _);
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.TryAddPlugin(String pluginId, IList<ModuleInfo> loadedModules)
    {
        return _registry.TryAdd(pluginId, loadedModules);
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.TryRemovePlugin(String pluginId, [NotNullWhen(true)] out IList<ModuleInfo>? loadedModules)
    {
        return _registry.TryRemove(pluginId, out loadedModules);
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.IsTracked(ModuleInfo moduleInfo)
    {
        return _providers.ContainsKey(moduleInfo);
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.TryGetPluginId(ModuleInfo moduleInfo, [NotNullWhen(true)] out String? pluginId)
    {
        foreach (KeyValuePair<String, IList<ModuleInfo>> entry in _registry)
        {
            if (entry.Value.Contains(moduleInfo))
            {
                pluginId = entry.Key;
                return true;
            }
        }

        pluginId = null;
        return false;
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.TryGetModuleType(ModuleInfo moduleInfo, [NotNullWhen(true)] out Type? moduleType)
    {
        return _moduleTypes.TryGetValue(moduleInfo, out moduleType);
    }

    /// <inheritdoc/>
    Task<IServiceProvider> IModuleRegistry.GetServiceProviderAsync(ModuleInfo moduleInfo, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Try to get the module info's service provided from the provider registry
        if (_providers.TryGetValue(moduleInfo, out IServiceProvider? serviceProvider) is false)
            throw new InvalidOperationException($"Could not determine {nameof(IServiceProvider)} for module {moduleInfo.Name}");

        // Return the service provider
        return Task.FromResult(serviceProvider);
    }

    /// <inheritdoc/>
    Boolean IModuleRegistry.ContainsPlugin(String pluginId)
    {
        return _registry.ContainsKey(pluginId);
    }
}
