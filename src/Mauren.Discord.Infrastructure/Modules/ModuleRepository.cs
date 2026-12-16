using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;
using Mauren.Extensions.Plugins;
using Microsoft.Extensions.Logging;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Coordinates Discord interaction module registration, lifecycle tracking, pre-flight validation, and command synchronization.
/// </summary>
/// <typeparam name="TContract">The plugin contract type.</typeparam>
internal class ModuleRepository<TContract> : IModuleRepository<TContract>, IPluginLifecycleHandler<TContract>, IModuleRegistry, IDisposable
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
    /// Discord socket client used to verify login state prior to REST synchronization.
    /// </summary>
    private readonly DiscordSocketClient _discordClient;

    /// <summary>
    /// Subscription handle to plugin loader lifecycle notifications.
    /// </summary>
    private readonly IDisposable _subscription;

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
    /// Initializes a new instance of <see cref="ModuleRepository{TContract}"/> and subscribes to plugin lifecycle events.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="pluginLoader">The plugin loader to subscribe to.</param>
    /// <param name="interactionService">The Discord.Net interaction service.</param>
    /// <param name="discordClient">The Discord socket client.</param>
    public ModuleRepository(ILogger<ModuleRepository<TContract>> logger, IPluginLoader<TContract> pluginLoader, 
        InteractionService interactionService, DiscordSocketClient discordClient)
    {
        _logger = logger;
        _interactionService = interactionService;
        _discordClient = discordClient;

        _registry = new ConcurrentDictionary<String, IList<ModuleInfo>>();
        _providers = new ConcurrentDictionary<ModuleInfo, IServiceProvider>();
        _moduleTypes = new ConcurrentDictionary<ModuleInfo, Type>();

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

                // Add the plugin context's service provider to the provider registry
                _providers.TryAdd(moduleInfo, pluginContext.Provider);
                // Add the plugin context's type to the module types registry
                _moduleTypes.TryAdd(moduleInfo, type);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Error))
                    _logger.Log(LogLevel.Error, exception, "Failed to add '{type}' from plugin '{pluginId}'", type.Name, pluginContext.Id);
            }
        }

        // Try to add the plugin context's loaded modules to the registry
        if (!_registry.TryAdd(pluginContext.Id, loadedModules))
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
        if (_registry.TryRemove(pluginContext.Id, out IList<ModuleInfo>? loadedModules) is false)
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
                // Remove the plugin context's service provider from the provider registry
                _providers.TryRemove(loadedModule, out IServiceProvider? _);
                // Remove the plugin context's type from the module types registry
                _moduleTypes.TryRemove(loadedModule, out Type? _);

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
        await ValidateCommandsAsync(cancellationToken).ConfigureAwait(false);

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
    Task<IServiceProvider> IModuleRegistry.GetServiceProviderAsync(ModuleInfo moduleInfo, CancellationToken cancellationToken)
    {
        // Try to get the module info's service provided from the provider registry
        if (_providers.TryGetValue(moduleInfo, out IServiceProvider? serviceProvider) is false)
            throw new InvalidOperationException($"Could not determine {nameof(IServiceProvider)} for module {moduleInfo.Name}");

        // Return the service provider
        return Task.FromResult(serviceProvider);
    }

    /// <inheritdoc/>
    Task<IReadOnlyList<LoadedCommandMetadata>> IModuleRepository<TContract>.GetLoadedCommandsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<LoadedCommandMetadata> commands = ProjectTopLevelCommands();
        return Task.FromResult(commands);
    }

    /// <inheritdoc/>
    Task<IReadOnlyList<CommandConflict>> IModuleRepository<TContract>.ValidateCommandsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<LoadedCommandMetadata> commands = ProjectTopLevelCommands();
        IReadOnlyList<CommandConflict> conflicts = FindConflicts(commands);
        return Task.FromResult(conflicts);
    }

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _subscription.Dispose();
    }

    /// <summary>
    /// Verifies client login state, logs untracked modules, and aborts if duplicate top-level commands exist.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A completed <see cref="Task"/> if validation passes; otherwise, a faulted <see cref="Task"/>.</returns>
    private Task ValidateCommandsAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Throw if cancellation is requested before we start
            cancellationToken.ThrowIfCancellationRequested();

            // If the client is not logged in or connected
            if (_discordClient.LoginState != LoginState.LoggedIn ||
                _discordClient.CurrentUser is null)
            {
                throw new InvalidOperationException(
                    "Cannot synchronize commands because the Discord client is not logged in.");
            }

            // Get all top-level commands
            IReadOnlyList<LoadedCommandMetadata> commands = ProjectTopLevelCommands();

            IEnumerable<LoadedCommandMetadata> untrackedCommands = commands.Where(command => !command.IsTrackedByHost);
            // Iterate over untracked commands
            foreach (LoadedCommandMetadata untrackedCommand in untrackedCommands)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.Log(LogLevel.Warning,
                        "Command '{CommandName}' ({CommandType}) in module '{ModuleName}' is not tracked.",
                        untrackedCommand.Name, untrackedCommand.CommandType, untrackedCommand.ModuleName);
                }
            }

            IReadOnlyList<CommandConflict> conflicts = FindConflicts(commands);
            // Iterate over command conflicts
            foreach (CommandConflict conflict in conflicts)
            {
                IEnumerable<String> summaries = conflict.Sources.Select(source =>
                    $"{source.ModuleName} (Assembly={source.AssemblyName}, PluginId={source.PluginId ?? "Untracked"})");
                String summary = String.Join(", ", summaries);

                if (_logger.IsEnabled(LogLevel.Error))
                {
                    _logger.Log(LogLevel.Error,
                        "Duplicate command conflict: {CommandType} '/{CommandName}' defined {Count} times across [{Sources}]",
                        conflict.CommandType, conflict.CommandName, conflict.Sources.Count, summary);
                }
            }

            if (conflicts.Count != 0)
            {
                IEnumerable<String> conflictingNames = conflicts
                    .Select(conflict => $"{conflict.CommandType}:{conflict.CommandName}");

                throw new InvalidOperationException(
                    $"Command sync aborted due to duplicate top-level command(s): {String.Join(", ", conflictingNames)}");
            }

            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    /// <summary>
    /// Projects all top-level Discord application commands from <see cref="InteractionService.Modules"/>.
    /// </summary>
    /// <returns>A read-only list of projected top-level command metadata.</returns>
    private IReadOnlyList<LoadedCommandMetadata> ProjectTopLevelCommands()
    {
        // Build reverse lookup: ModuleInfo -> PluginId from _registry
        Dictionary<ModuleInfo, String> lookup = new();
        foreach (KeyValuePair<String, IList<ModuleInfo>> entry in _registry)
        {
            foreach (ModuleInfo module in entry.Value)
            {
                lookup[module] = entry.Key;
            }
        }

        List<LoadedCommandMetadata> results = [];
        foreach (ModuleInfo module in _interactionService.Modules)
        {
            // Skip submodules
            if (module.IsSubModule)
            {
                continue;
            }

            // Determine if the module is tracked by the providers registry
            Boolean isTracked = _providers.ContainsKey(module);
            lookup.TryGetValue(module, out String? pluginId);
            String assemblyName = _moduleTypes.TryGetValue(module, out Type? moduleType)
                ? moduleType.Assembly.GetName().Name ?? "Unknown"
                : "Untracked";

            if (module.IsSlashGroup &&
                !String.IsNullOrWhiteSpace(module.SlashGroupName))
            {
                LoadedCommandMetadata commandMetadata = new()
                {
                    Name = module.SlashGroupName,
                    CommandType = CommandType.Slash,
                    GroupName = module.Name,
                    ModuleName =  module.Name,
                    AssemblyName = assemblyName,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                };
                results.Add(commandMetadata);
            }

            // Iterate over the module's slash commands
            foreach (SlashCommandInfo slashCommandInfo in module.SlashCommands)
            {
                // If the module is configured to be a slash group
                if (module.IsSlashGroup &&
                    !slashCommandInfo.IgnoreGroupNames)
                {
                    continue;
                }

                LoadedCommandMetadata loadedCommandMetadata = new()
                {
                    Name = slashCommandInfo.Name,
                    CommandType = CommandType.Slash,
                    GroupName = null,
                    ModuleName = module.Name,
                    AssemblyName = assemblyName,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                };
                results.Add(loadedCommandMetadata);
            }
                
            // Iterate over the module's context commands
            foreach (ContextCommandInfo contextCommandInfo in module.ContextCommands)
            {
                CommandType commandType = contextCommandInfo.CommandType switch
                {
                    ApplicationCommandType.User => CommandType.User,
                    ApplicationCommandType.Message => CommandType.Message,
                    ApplicationCommandType.Slash => CommandType.Slash,
                        
                    _ => throw new NotSupportedException($"{contextCommandInfo.CommandType} is not supported"),
                };

                LoadedCommandMetadata loadedCommandMetadata = new()
                {
                    Name = contextCommandInfo.Name,
                    CommandType = commandType,
                    GroupName = null,
                    ModuleName = module.Name,
                    AssemblyName = assemblyName,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                };
                results.Add(loadedCommandMetadata);
            }
        }
            
        return results;
    }

    /// <summary>
    /// Groups projected commands by type and case-insensitive name to identify duplicate top-level collisions.
    /// </summary>
    /// <param name="commands">The projected top-level commands to inspect.</param>
    /// <returns>A read-only list of detected <see cref="CommandConflict"/> instances.</returns>
    private static IReadOnlyList<CommandConflict> FindConflicts(IReadOnlyList<LoadedCommandMetadata> commands)
    {
        List<CommandConflict> conflicts = [];

        // Group commands that have the same identifiers
        IEnumerable<IGrouping<CommandIdentifier, LoadedCommandMetadata>> groups = commands
            // Group commands by command name and command type
            .GroupBy(command => new CommandIdentifier(command.CommandType, command.Name.ToUpperInvariant()))
            // Filter to groups that have more than one entry (conflicting entries)
            .Where(group => group.Count() > 1);

        // Iterate over conflict groups
        foreach (IGrouping<CommandIdentifier, LoadedCommandMetadata> group in groups)
        {
            // Create a snapshot of the conflicting command metadata items
            List<LoadedCommandMetadata> sources = [.. group];

            // Initialize a command conflict instance
            CommandConflict conflict = new()
            {
                CommandName = group.Key.Name,
                CommandType = group.Key.CommandType,
                Sources = sources,
            };
            // Add the command conflict instance to the list of conflicts
            conflicts.Add(conflict);
        }

        return conflicts;
    }
    
    /// <summary>
    /// Composite key used to detect case-insensitive command collisions per <see cref="CommandType"/>.
    /// </summary>
    /// <param name="CommandType">The Discord application command type.</param>
    /// <param name="Name">The normalized uppercase command name.</param>
    private sealed record CommandIdentifier(CommandType CommandType, String Name);
}