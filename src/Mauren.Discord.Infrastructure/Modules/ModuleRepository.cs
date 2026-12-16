using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Discord.Interactions;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Extensions.Plugins;
using Microsoft.Extensions.Logging;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Coordinates Discord interaction module registration, lifecycle tracking, and command synchronization.
/// </summary>
/// <typeparam name="TContract">The plugin contract type.</typeparam>
internal class ModuleRepository<TContract> : IModuleRepository<TContract>, IPluginLifecycleHandler<TContract>, IDisposable
{
    /// <summary>
    /// Logger instance for module registration and command sync diagnostics.
    /// </summary>
    private readonly ILogger<ModuleRepository<TContract>> _logger;

    /// <summary>
    /// Discord.Net interaction service owning registered command modules.
    /// </summary>
    private readonly InteractionService _interactionService;

    /// <summary>
    /// Registry tracking loaded Discord modules and their owning plugins.
    /// </summary>
    private readonly IModuleRegistry _moduleRegistry;

    /// <summary>
    /// Validator responsible for pre-flight command validation prior to REST sync.
    /// </summary>
    private readonly IModuleValidator _moduleValidator;

    /// <summary>
    /// Subscription handle to plugin loader lifecycle notifications.
    /// </summary>
    private readonly IDisposable _subscription;

    /// <summary>
    /// Initializes a new instance of <see cref="ModuleRepository{TContract}"/> and subscribes to plugin lifecycle events.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="pluginLoader">The plugin loader to subscribe to.</param>
    /// <param name="interactionService">The Discord.Net interaction service.</param>
    /// <param name="moduleRegistry">The module registry.</param>
    /// <param name="moduleValidator">The module command validator.</param>
    public ModuleRepository(
        ILogger<ModuleRepository<TContract>> logger,
        IPluginLoader<TContract> pluginLoader,
        InteractionService interactionService,
        IModuleRegistry moduleRegistry,
        IModuleValidator moduleValidator)
    {
        _logger = logger;
        _interactionService = interactionService;
        _moduleRegistry = moduleRegistry;
        _moduleValidator = moduleValidator;

        _subscription = pluginLoader.Subscribe(this);
    }

    /// <inheritdoc/>
    async ValueTask IPluginLifecycleHandler<TContract>.OnLoadedAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        IModuleRepository<TContract> moduleRepository = this;
        await moduleRepository.LoadModulesAsync(pluginContext, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    async ValueTask IPluginLifecycleHandler<TContract>.OnUnloadingAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        IModuleRepository<TContract> moduleRepository = this;
        await moduleRepository.UnloadModulesAsync(pluginContext, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    async Task IModuleRepository<TContract>.LoadModulesAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        // Construct a collection to track successfully loaded modules for the provided plugin context
        IList<ModuleInfo> loadedModules = [];

        // Iterate over the collection of types from the plugin context
        foreach (Type type in pluginContext.Types)
        {
            // Throw if cancellation is requested
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // Add the provided type as a module and provide the plugin context's service provider
                ModuleInfo moduleInfo = await _interactionService.AddModuleAsync(type, pluginContext.Provider)
                    .ConfigureAwait(false);

                // Add the received module info to the list of loaded modules
                loadedModules.Add(moduleInfo);

                // Track the module's service provider and declaring type in the registry
                _moduleRegistry.TrackModule(moduleInfo, pluginContext.Provider, type);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Error))
                    _logger.Log(LogLevel.Error, exception, "Failed to add '{type}' from plugin '{pluginId}'", type.Name, pluginContext.Id);
            }
        }

        // Try to add the plugin context's loaded modules to the registry
        if (!_moduleRegistry.TryAddPlugin(pluginContext.Id, loadedModules))
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logger.Log(LogLevel.Error, "Failed to register loaded modules from plugin '{pluginId}'", pluginContext.Id);

            return;
        }

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.Log(LogLevel.Information, "Successfully added {count} modules from plugin '{pluginId}'", loadedModules.Count, pluginContext.Id);
    }

    /// <inheritdoc/>
    async Task IModuleRepository<TContract>.UnloadModulesAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        // Try to remove the plugin context's loaded modules from the registry
        if (_moduleRegistry.TryRemovePlugin(pluginContext.Id, out IList<ModuleInfo>? loadedModules) is false)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logger.Log(LogLevel.Error, "Failed to unregister loaded modules from plugin '{pluginId}'", pluginContext.Id);

            return;
        }

        // Iterate over the collection of module info instances from the registry
        foreach (ModuleInfo loadedModule in loadedModules)
        {
            // Throw if cancellation is requested
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // Untrack the module's service provider and declaring type from the registry
                _moduleRegistry.UntrackModule(loadedModule);

                // Remove the module from the interaction service
                await _interactionService.RemoveModuleAsync(loadedModule).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Error))
                    _logger.Log(LogLevel.Error, exception, "Failed to remove '{module}' from plugin '{pluginId}'", loadedModule.Name, pluginContext.Id);
            }
        }

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.Log(LogLevel.Information, "Successfully removed {count} modules from plugin '{pluginId}'", loadedModules.Count, pluginContext.Id);
    }

    /// <inheritdoc/>
    async Task IModuleRepository.SyncCommandsAsync(UInt64? guildId, CancellationToken cancellationToken)
    {
        // Throw if cancellation is requested before we start
        cancellationToken.ThrowIfCancellationRequested();

        // Validate tracked command state
        await _moduleValidator.ValidateBeforeSyncAsync(cancellationToken)
            .ConfigureAwait(false);

        // Try to sync commands stored in the interaction service
        try
        {
            if (guildId.HasValue)
            {
                await _interactionService.RegisterCommandsToGuildAsync(guildId.Value, deleteMissing: true)
                    .ConfigureAwait(false);

                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.Log(LogLevel.Information, "Successfully synchronized slash commands to guild '{guildId}'.",
                        guildId.Value);
            }
            else
            {
                // Sync globally (can take up to an hour to cache on Discord's end)
                await _interactionService.RegisterCommandsGloballyAsync(deleteMissing: true)
                    .ConfigureAwait(false);

                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.Log(LogLevel.Information, "Successfully synchronized slash commands globally.");
            }
        }
        catch (Exception exception)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logger.Log(LogLevel.Error, exception, "Failed to synchronize commands with the Discord API.");

            // Re-throw
            throw;
        }
    }

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _subscription.Dispose();
    }
}
