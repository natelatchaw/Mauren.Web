using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.Rest;
using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;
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
    /// Discord socket client used for REST application command inspection and deletion.
    /// </summary>
    private readonly DiscordSocketClient _socketClient;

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
    /// Persistent store tracking locally disabled commands and scope policies.
    /// </summary>
    private readonly ICommandStateStore _commandStateStore;

    /// <summary>
    /// Subscription handle to plugin loader lifecycle notifications.
    /// </summary>
    private readonly IDisposable _subscription;

    /// <summary>
    /// Serializes module registration, unloading, and command synchronization operations.
    /// </summary>
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    /// <summary>
    /// Initializes a new instance of <see cref="ModuleRepository{TContract}"/> and subscribes to plugin lifecycle events.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="pluginLoader">The plugin loader to subscribe to.</param>
    /// <param name="socketClient">The Discord socket client.</param>
    /// <param name="interactionService">The Discord.Net interaction service.</param>
    /// <param name="moduleRegistry">The module registry.</param>
    /// <param name="moduleValidator">The module command validator.</param>
    /// <param name="commandStateStore">The local command state store.</param>
    public ModuleRepository(
        ILogger<ModuleRepository<TContract>> logger,
        IPluginLoader<TContract> pluginLoader,
        DiscordSocketClient socketClient,
        InteractionService interactionService,
        IModuleRegistry moduleRegistry,
        IModuleValidator moduleValidator,
        ICommandStateStore commandStateStore)
    {
        _logger = logger;
        _socketClient = socketClient;
        _interactionService = interactionService;
        _moduleRegistry = moduleRegistry;
        _moduleValidator = moduleValidator;
        _commandStateStore = commandStateStore;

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
    async Task IModuleRepository<TContract>.LoadModulesAsync(
        IPluginContext<TContract> pluginContext,
        CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadModulesCoreAsync(pluginContext, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <inheritdoc/>
    async Task IModuleRepository<TContract>.UnloadModulesAsync(
        IPluginContext<TContract> pluginContext,
        CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await UnloadModulesCoreAsync(pluginContext, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <inheritdoc/>
    async Task IModuleRepository.SyncCommandsAsync(
        UInt64? guildId,
        CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SyncCommandsCoreAsync(guildId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <inheritdoc/>
    async Task IModuleRepository.DeployCommandAsync(CommandMetadata commandMetadata, UInt64? guildId,
        CancellationToken cancellationToken)
    {
        if (_commandStateStore.IsCommandOrParentDisabled(commandMetadata))
        {
            throw new InvalidOperationException(
                $"Cannot deploy {commandMetadata.CommandName} because it is disabled locally");
        }

        await _syncLock
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        try
        {
            ModuleInfo? moduleInfo = commandMetadata.CommandType switch
            {
                CommandType.Slash => _interactionService.Modules
                    .Where(module => !module.IsSubModule)
                    .Where(module => module.IsSlashGroup)
                    .Where(module => String.Equals(module.SlashGroupName, commandMetadata.CommandName, StringComparison.OrdinalIgnoreCase))
                    .FirstOrDefault(module => MatchesAssembly(module, commandMetadata.AssemblyName)),
                _ => null,
            };

            if (moduleInfo is not null)
            {
                await _interactionService
                    .AddModulesAsync(guildId, deleteMissing: false, [moduleInfo])
                    .ConfigureAwait(false);

                return;
            }

            IApplicationCommandInfo commandInfo = FindCommandInfo(commandMetadata) switch
            {
                { } value => value,
                _ => throw new InvalidOperationException(
                    $"Loaded command '{commandMetadata.CommandName}' ({commandMetadata.CommandType}) was not found"),
            };

            await _interactionService
                .AddCommandsAsync(guildId, deleteMissing: false, [commandInfo])
                .ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <inheritdoc/>
    async Task IModuleRepository.UndeployCommandAsync(CommandMetadata commandMetadata, UInt64? guildId,
        UInt64? remoteCommandId, Boolean disableLocally, CancellationToken cancellationToken)
    {
        await _syncLock
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        try
        {
            ApplicationCommandType commandType = commandMetadata.CommandType switch
            {
                CommandType.Slash => ApplicationCommandType.Slash,
                CommandType.User => ApplicationCommandType.User,
                CommandType.Message => ApplicationCommandType.Message,
                _ => throw new NotSupportedException()
            };

            if (guildId.HasValue)
            {
                IReadOnlyCollection<RestGuildCommand> remoteCommands = await _socketClient.Rest
                    .GetGuildApplicationCommands(guildId.Value)
                    .ConfigureAwait(false);

                RestGuildCommand? matchingCommand = remoteCommands
                    .FirstOrDefault(command =>
                        (remoteCommandId.HasValue &&
                         command.Id == remoteCommandId.Value) ||
                        (command.Type == commandType &&
                         String.Equals(command.Name, commandMetadata.CommandName, StringComparison.OrdinalIgnoreCase)));

                if (matchingCommand is not null)
                {
                    await matchingCommand
                        .DeleteAsync()
                        .ConfigureAwait(false);
                }
            }
            else
            {
                IReadOnlyCollection<RestGlobalCommand> remoteCommands = await _socketClient.Rest
                    .GetGlobalApplicationCommands()
                    .ConfigureAwait(false);

                RestGlobalCommand? matchingCommand = remoteCommands
                    .FirstOrDefault(command =>
                        (remoteCommandId.HasValue &&
                         command.Id == remoteCommandId.Value) ||
                        (command.Type == commandType &&
                         String.Equals(command.Name, commandMetadata.CommandName, StringComparison.OrdinalIgnoreCase)));

                if (matchingCommand is not null)
                {
                    await matchingCommand
                        .DeleteAsync()
                        .ConfigureAwait(false);
                }
            }

            if (disableLocally && !String.IsNullOrWhiteSpace(commandMetadata.AssemblyName))
            {
                String key = CommandStateKey.ForCommand(commandMetadata);
                await _commandStateStore
                    .SetDisabledAsync(key, isDisabled: true, reason: "Undeployed from Discord", cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _subscription.Dispose();
        _syncLock.Dispose();
    }

    /// <summary>
    /// Discovers, registers, and tracks interaction modules from the provided plugin context without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="pluginContext">The isolated plugin context containing the discovered types and scoped service provider.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous load and registration operation.</returns>
    private async Task LoadModulesCoreAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        // Idempotent reload guard: unload existing modules if this plugin is already registered
        if (_moduleRegistry.ContainsPlugin(pluginContext.Id))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.Log(LogLevel.Warning,
                    "Plugin '{PluginId}' is already registered; unloading existing modules before reloading.",
                    pluginContext.Id);
            }

            // Unload the plugin context
            await UnloadModulesCoreAsync(pluginContext, cancellationToken).ConfigureAwait(false);
        }

        // Construct a collection to track successfully loaded modules for the provided plugin context
        IList<ModuleInfo> loadedModules = [];

        try
        {
            // Iterate over the collection of types from the plugin context
            foreach (Type type in pluginContext.Types)
            {
                // Throw if cancellation is requested
                cancellationToken.ThrowIfCancellationRequested();

                // If the type is a submodule (grouped command/etc)
                if (IsNestedModuleSubgroup(type))
                {
                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        _logger.Log(LogLevel.Debug,
                            "Skipping nested submodule '{Type}' from plugin '{PluginId}' because its declaring module '{DeclaringType}' registers it",
                            type.FullName, pluginContext.Id, type.DeclaringType!.FullName);
                    }

                    // Skip the type
                    continue;
                }

                // Add the provided type as a module and provide the plugin context's service provider
                ModuleInfo moduleInfo = await _interactionService.AddModuleAsync(type, pluginContext.Provider)
                    .ConfigureAwait(false);

                // Add the received module info to the list of loaded modules
                loadedModules.Add(moduleInfo);

                // Track the module's service provider and declaring type in the registry
                _moduleRegistry.TrackModule(moduleInfo, pluginContext.Provider, type);
            }

            // Try to add the plugin context's loaded modules to the registry
            if (!_moduleRegistry.TryAddPlugin(pluginContext.Id, loadedModules))
            {
                if (_logger.IsEnabled(LogLevel.Error))
                {
                    _logger.Log(LogLevel.Error,
                        "Failed to register loaded modules from plugin '{pluginId}'; rolling back", pluginContext.Id);
                }

                await RollbackLoadedModulesAsync(pluginContext, loadedModules).ConfigureAwait(false);
                return;
            }
        }
        catch (OperationCanceledException)
        {
            await RollbackLoadedModulesAsync(pluginContext, loadedModules).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(LogLevel.Error, exception,
                    "Failed to load modules from plugin '{PluginId}'; rolling back {Count} module(s)", pluginContext.Id,
                    loadedModules.Count);
            }

            await RollbackLoadedModulesAsync(pluginContext, loadedModules).ConfigureAwait(false);
            throw;
        }

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.Log(LogLevel.Information, "Successfully added {count} modules from plugin '{pluginId}'",
                loadedModules.Count, pluginContext.Id);

        await LogLoadTimeConflictsAsync(pluginContext.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Unregisters and cleans up interaction modules associated with the provided plugin context without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="pluginContext">The plugin context whose associated modules should be removed from the host.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous unload and cleanup operation.</returns>
    private async Task UnloadModulesCoreAsync(IPluginContext<TContract> pluginContext, CancellationToken cancellationToken)
    {
        Int32 removedCount = 0;

        // Try to remove the plugin context's loaded modules from the registry
        if (_moduleRegistry.TryRemovePlugin(pluginContext.Id, out IList<ModuleInfo>? loadedModules))
        {
            foreach (ModuleInfo loadedModule in loadedModules)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    _moduleRegistry.UntrackModule(loadedModule);
                    await _interactionService.RemoveModuleCleanlyAsync(loadedModule).ConfigureAwait(false);
                    removedCount++;
                }
                catch (Exception exception)
                {
                    if (_logger.IsEnabled(LogLevel.Error))
                    {
                        _logger.Log(LogLevel.Error, exception, "Failed to remove '{ModuleName}' from plugin '{PluginId}'",
                            loadedModule.Name, pluginContext.Id);
                    }
                }
            }
        }
        else if (_logger.IsEnabled(LogLevel.Warning))
        {
            _logger.Log(LogLevel.Warning, "No tracked modules found in registry for '{PluginId}'; running orphan sweep",
                pluginContext.Id);
        }

        // Sweep any remaining untracked/rogue ModuleInfo instances belonging to the unloading plugin
        Int32 orphanCount = await SweepOrphanModulesAsync(pluginContext).ConfigureAwait(false);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.Log(LogLevel.Information,
                "Successfully removed {RemovedCount} tracked and {OrphanCount} orphan module(s) from plugin '{PluginId}'",
                removedCount, orphanCount, pluginContext.Id);
        }
    }

    /// <summary>
    /// Validates and synchronizes currently loaded interaction modules with the Discord API without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="guildId">The optional Discord guild identifier, or <see langword="null"/> for global registration.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous sync operation.</returns>
    private async Task SyncCommandsCoreAsync(UInt64? guildId, CancellationToken cancellationToken)
    {
        // Throw if cancellation is requested before we start
        cancellationToken.ThrowIfCancellationRequested();

        // Validate tracked command state
        await _moduleValidator.ValidateBeforeSyncAsync(cancellationToken)
            .ConfigureAwait(false);

        // Try to sync commands stored in the interaction service
        try
        {
            List<ModuleInfo> enabledModules = [];
            List<IApplicationCommandInfo> enabledCommands = [];
            HashSet<(ApplicationCommandType Type, String Name)> enabledKeys = [];

            foreach (ModuleInfo moduleInfo in _interactionService.Modules)
            {
                if (moduleInfo.IsSubModule)
                {
                    continue;
                }

                if (moduleInfo.IsSlashGroup && !String.IsNullOrWhiteSpace(moduleInfo.SlashGroupName))
                {
                    if (_moduleRegistry.TryGetMetadata(moduleInfo, out CommandMetadata? groupMetadata) &&
                        !_commandStateStore.IsCommandOrParentDisabled(groupMetadata))
                    {
                        enabledModules.Add(moduleInfo);
                        enabledKeys.Add((ApplicationCommandType.Slash, moduleInfo.SlashGroupName.ToLowerInvariant()));
                    }

                    continue;
                }

                foreach (SlashCommandInfo slashCommandInfo in moduleInfo.SlashCommands)
                {
                    if (!_moduleRegistry.TryGetMetadata(slashCommandInfo, out CommandMetadata? commandMetadata) ||
                        _commandStateStore.IsCommandOrParentDisabled(commandMetadata))
                    {
                        continue;
                    }

                    enabledCommands.Add(slashCommandInfo);
                    enabledKeys.Add((slashCommandInfo.CommandType, slashCommandInfo.Name.ToLowerInvariant()));
                }

                foreach (ContextCommandInfo contextCommandInfo in moduleInfo.ContextCommands)
                {
                    if (!_moduleRegistry.TryGetMetadata(contextCommandInfo, out CommandMetadata? commandMetadata) ||
                        _commandStateStore.IsCommandOrParentDisabled(commandMetadata))
                    {
                        continue;
                    }

                    enabledCommands.Add(contextCommandInfo);
                    enabledKeys.Add((contextCommandInfo.CommandType, contextCommandInfo.Name.ToLowerInvariant()));
                }
            }

            // Upsert enabled groups and standalone commands
            if (enabledModules.Count > 0)
            {
                await _interactionService
                    .AddModulesAsync(guildId, deleteMissing: false, enabledModules)
                    .ConfigureAwait(false);
            }

            if (enabledCommands.Count > 0)
            {
                await _interactionService
                    .AddCommandsAsync(guildId, deleteMissing: false, enabledCommands)
                    .ConfigureAwait(false);
            }

            if (guildId.HasValue)
            {
                IReadOnlyCollection<RestGuildCommand> remoteCommands = await _socketClient.Rest
                    .GetGuildApplicationCommands(guildId.Value)
                    .ConfigureAwait(false);

                foreach (RestGuildCommand remoteCommand in remoteCommands)
                {
                    if (enabledKeys.Contains((remoteCommand.Type, remoteCommand.Name.ToLowerInvariant())))
                    {
                        continue;
                    }

                    await remoteCommand
                        .DeleteAsync()
                        .ConfigureAwait(false);
                }
            }
            else
            {
                IReadOnlyCollection<RestGlobalCommand> remoteCommands = await _socketClient.Rest
                    .GetGlobalApplicationCommands()
                    .ConfigureAwait(false);

                foreach (RestGlobalCommand remoteCommand in remoteCommands)
                {
                    if (enabledKeys.Contains((remoteCommand.Type, remoteCommand.Name.ToLowerInvariant())))
                    {
                        continue;
                    }

                    await remoteCommand
                        .DeleteAsync()
                        .ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(LogLevel.Error, exception, "Failed to synchronize commands with the Discord API.");
            }

            // Re-throw
            throw;
        }
    }

    /// <summary>
    /// Rolls back partially loaded interaction modules from both the module registry and Discord's interaction service,
    /// and sweeps any untracked modules left behind by a failed <see cref="InteractionService.AddModuleAsync"/> call.
    /// </summary>
    /// <param name="pluginContext">The plugin context being rolled back.</param>
    /// <param name="loadedModules">The modules added prior to failure or cancellation.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous rollback operation.</returns>
    private async Task RollbackLoadedModulesAsync(
        IPluginContext<TContract> pluginContext,
        IList<ModuleInfo> loadedModules)
    {
        foreach (ModuleInfo moduleInfo in loadedModules)
        {
            try
            {
                _moduleRegistry.UntrackModule(moduleInfo);
                await _interactionService.RemoveModuleCleanlyAsync(moduleInfo).ConfigureAwait(false);
            }
            catch (Exception rollbackException)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.Log(LogLevel.Warning, rollbackException,
                        "Failed to rollback module '{ModuleName}' during cleanup", moduleInfo.Name);
                }
            }
        }

        await SweepOrphanModulesAsync(pluginContext).ConfigureAwait(false);
    }

    /// <summary>
    /// Logs warnings at load time if the newly registered plugin introduces top-level command collisions.
    /// </summary>
    /// <param name="pluginId">The identifier of the newly loaded plugin.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous validation check.</returns>
    private async Task LogLoadTimeConflictsAsync(String pluginId, CancellationToken cancellationToken)
    {
        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator
            .ValidateCommandsAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (CommandConflict conflict in conflicts)
        {
            Boolean involvesLoadedPlugin = conflict.Sources
                .Any(source => String.Equals(source.PluginId, pluginId, StringComparison.Ordinal));

            if (!involvesLoadedPlugin)
            {
                continue;
            }

            if (_logger.IsEnabled(LogLevel.Warning))
            {
                IEnumerable<String> sources = conflict.Sources
                    .Select(source => $"{source.ModuleName} (PluginId={source.PluginId ?? "Untracked"})");

                _logger.Log(LogLevel.Warning,
                    "Loaded plugin '{PluginId}' introduces a command conflict: {CommandType} '/{CommandName}' across [{Sources}]",
                    pluginId, conflict.CommandType, conflict.CommandName, String.Join(", ", sources));
            }
        }
    }

    /// <summary>
    /// Scans <see cref="InteractionService.Modules"/> for any remaining untracked modules originating from the
    /// specified plugin context, logs a warning, and removes them so the plugin's load context can unload cleanly.
    /// </summary>
    /// <param name="pluginContext">The unloading or rolling-back plugin context.</param>
    /// <returns>The number of orphan modules removed.</returns>
    private async Task<Int32> SweepOrphanModulesAsync(IPluginContext<TContract> pluginContext)
    {
        HashSet<String> pluginTypeNames = pluginContext.Types
            .Select(type => type.Name)
            .ToHashSet(StringComparer.Ordinal);

        List<ModuleInfo> snapshot = [.. _interactionService.Modules];
        Int32 orphanCount = 0;

        foreach (ModuleInfo moduleInfo in snapshot)
        {
            Boolean isUntrackedPluginModule = !_moduleRegistry.IsTracked(moduleInfo) &&
                                              pluginTypeNames.Contains(moduleInfo.Name);

            if (!isUntrackedPluginModule)
            {
                continue;
            }

            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.Log(LogLevel.Warning,
                    "Found orphan module '{ModuleName}' during unload of plugin '{PluginId}'; removing it",
                    moduleInfo.Name, pluginContext.Id);
            }

            try
            {
                _moduleRegistry.UntrackModule(moduleInfo);
                await _interactionService.RemoveModuleCleanlyAsync(moduleInfo).ConfigureAwait(false);
                orphanCount++;
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Error))
                {
                    _logger.Log(LogLevel.Error, exception,
                        "Failed to remove orphan module '{ModuleName}' from plugin '{PluginId}'", moduleInfo.Name,
                        pluginContext.Id);
                }
            }
        }

        return orphanCount;
    }

    /// <summary>
    /// Determines whether the specified module <see cref="Type"/> is a nested submodule whose declaring type
    /// is also an interaction module (and therefore already discovered by Discord.Net when loading the parent).
    /// </summary>
    /// <param name="type">The candidate module CLR type.</param>
    /// <returns><see langword="true"/> if the type is a nested submodule; otherwise, <see langword="false"/>.</returns>
    private static Boolean IsNestedModuleSubgroup(Type type)
    {
        return type is { IsNested: true, DeclaringType: not null } &&
               typeof(IInteractionModuleBase).IsAssignableFrom(type.DeclaringType);
    }

    /// <summary>
    /// Determines whether the specified <paramref name="moduleInfo"/> belongs to the assembly named <paramref name="assemblyName"/>.
    /// </summary>
    /// <param name="moduleInfo">The Discord module metadata.</param>
    /// <param name="assemblyName">The simple assembly name to match against.</param>
    /// <returns><see langword="true"/> if the module's declaring type is in <paramref name="assemblyName"/>; otherwise, <see langword="false"/>.</returns>
    private Boolean MatchesAssembly(ModuleInfo moduleInfo, String assemblyName)
    {
        return _moduleRegistry.TryGetModuleType(moduleInfo, out Type? moduleType) &&
               String.Equals(moduleType.Assembly.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Finds the loaded standalone <see cref="IApplicationCommandInfo"/> matching the specified <paramref name="commandMetadata"/>.
    /// </summary>
    /// <param name="commandMetadata">The command metadata describing the assembly, type, and command name.</param>
    /// <returns>The matching <see cref="IApplicationCommandInfo"/> if found; otherwise, <see langword="null"/>.</returns>
    private IApplicationCommandInfo? FindCommandInfo(CommandMetadata commandMetadata)
    {
        foreach (ModuleInfo module in _interactionService.Modules)
        {
            if (module.IsSubModule || !MatchesAssembly(module, commandMetadata.AssemblyName))
            {
                continue;
            }

            if (commandMetadata.CommandType == CommandType.Slash && !module.IsSlashGroup)
            {
                ApplicationCommandType commandType = commandMetadata.CommandType switch
                {
                    CommandType.Slash => ApplicationCommandType.Slash,
                    CommandType.User => ApplicationCommandType.User,
                    CommandType.Message => ApplicationCommandType.Message,
                    _ => throw new NotSupportedException(),
                };

                SlashCommandInfo? slashCommandInfo = module.SlashCommands
                    .FirstOrDefault(command =>
                        command.CommandType == commandType &&
                        String.Equals(command.Name, commandMetadata.CommandName, StringComparison.OrdinalIgnoreCase));

                if (slashCommandInfo is not null)
                {
                    return slashCommandInfo;
                }
            }
            else if (commandMetadata.CommandType is CommandType.User or CommandType.Message)
            {
                ApplicationCommandType commandType = commandMetadata.CommandType switch
                {
                    CommandType.Slash => ApplicationCommandType.Slash,
                    CommandType.User => ApplicationCommandType.User,
                    CommandType.Message => ApplicationCommandType.Message,
                    _ => throw new NotSupportedException(),
                };

                ContextCommandInfo? contextCommandInfo = module.ContextCommands
                    .FirstOrDefault(command =>
                        command.CommandType == commandType &&
                        String.Equals(command.Name, commandMetadata.CommandName, StringComparison.OrdinalIgnoreCase));

                if (contextCommandInfo is not null)
                {
                    return contextCommandInfo;
                }
            }
        }

        return null;
    }
}
