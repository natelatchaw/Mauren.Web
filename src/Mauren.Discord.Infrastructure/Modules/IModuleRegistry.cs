using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Discord.Interactions;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Tracks registered Discord interaction modules, their owning plugins, and their scoped <see cref="IServiceProvider"/> instances.
/// </summary>
internal interface IModuleRegistry
{
    /// <summary>
    /// Records the scoped <see cref="IServiceProvider"/> and declaring <see cref="Type"/> for a registered module.
    /// </summary>
    /// <param name="moduleInfo">The registered Discord module metadata.</param>
    /// <param name="serviceProvider">The owning plugin's scoped service provider.</param>
    /// <param name="moduleType">The declaring CLR <see cref="Type"/> of the module.</param>
    void TrackModule(ModuleInfo moduleInfo, IServiceProvider serviceProvider, Type moduleType);

    /// <summary>
    /// Removes tracking entries for a previously registered module.
    /// </summary>
    /// <param name="moduleInfo">The Discord module metadata to untrack.</param>
    void UntrackModule(ModuleInfo moduleInfo);

    /// <summary>
    /// Associates a plugin identifier with its loaded interaction modules.
    /// </summary>
    /// <param name="pluginId">The unique plugin context identifier.</param>
    /// <param name="loadedModules">The modules loaded for the plugin.</param>
    /// <returns><see langword="true"/> if the plugin entry was added; otherwise, <see langword="false"/>.</returns>
    Boolean TryAddPlugin(String pluginId, IList<ModuleInfo> loadedModules);

    /// <summary>
    /// Removes a plugin's module list from the registry.
    /// </summary>
    /// <param name="pluginId">The unique plugin context identifier.</param>
    /// <param name="loadedModules">When this method returns <see langword="true"/>, contains the removed modules.</param>
    /// <returns><see langword="true"/> if the plugin entry was found and removed; otherwise, <see langword="false"/>.</returns>
    Boolean TryRemovePlugin(String pluginId, [NotNullWhen(true)] out IList<ModuleInfo>? loadedModules);

    /// <summary>
    /// Determines whether the specified <paramref name="moduleInfo"/> is tracked by the host registry.
    /// </summary>
    /// <param name="moduleInfo">The Discord module metadata.</param>
    /// <returns><see langword="true"/> if tracked; otherwise, <see langword="false"/>.</returns>
    Boolean IsTracked(ModuleInfo moduleInfo);

    /// <summary>
    /// Attempts to resolve the owning plugin identifier for the specified <paramref name="moduleInfo"/>.
    /// </summary>
    /// <param name="moduleInfo">The Discord module metadata.</param>
    /// <param name="pluginId">When this method returns <see langword="true"/>, contains the owning plugin identifier.</param>
    /// <returns><see langword="true"/> if found; otherwise, <see langword="false"/>.</returns>
    Boolean TryGetPluginId(ModuleInfo moduleInfo, [NotNullWhen(true)] out String? pluginId);

    /// <summary>
    /// Attempts to resolve the declaring CLR <see cref="Type"/> for the specified <paramref name="moduleInfo"/>.
    /// </summary>
    /// <param name="moduleInfo">The Discord module metadata.</param>
    /// <param name="moduleType">When this method returns <see langword="true"/>, contains the module CLR type.</param>
    /// <returns><see langword="true"/> if found; otherwise, <see langword="false"/>.</returns>
    Boolean TryGetModuleType(ModuleInfo moduleInfo, [NotNullWhen(true)] out Type? moduleType);

    /// <summary>
    /// Gets the <see cref="IServiceProvider"/> for the specified <paramref name="moduleInfo"/>.
    /// </summary>
    /// <param name="moduleInfo">The registered Discord module metadata.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The <see cref="IServiceProvider"/> associated with the module.</returns>
    Task<IServiceProvider> GetServiceProviderAsync(ModuleInfo moduleInfo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether the specified plugin identifier already has registered modules in the registry.
    /// </summary>
    /// <param name="pluginId">The unique plugin context identifier.</param>
    /// <returns><see langword="true"/> if the plugin is currently registered; otherwise, <see langword="false"/>.</returns>
    Boolean ContainsPlugin(String pluginId);
}
