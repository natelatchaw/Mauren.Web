using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using Discord.Interactions;
using Discord.WebSocket;
using Discord;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;
using Microsoft.Extensions.Logging;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Validates Discord interaction module command registrations and detects top-level command collisions.
/// </summary>
internal sealed class ModuleValidator : IModuleValidator
{
    /// <summary>
    /// Logger instance for module validation and conflict diagnostics.
    /// </summary>
    private readonly ILogger<ModuleValidator> _logger;

    /// <summary>
    /// Discord.Net interaction service owning registered command modules.
    /// </summary>
    private readonly InteractionService _interactionService;

    /// <summary>
    /// Discord socket client used to verify login state prior to REST synchronization.
    /// </summary>
    private readonly DiscordSocketClient _discordClient;

    /// <summary>
    /// Registry tracking loaded Discord modules and their owning plugins.
    /// </summary>
    private readonly IModuleRegistry _moduleRegistry;

    /// <summary>
    /// Initializes a new instance of <see cref="ModuleValidator"/>.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="interactionService">The Discord.Net interaction service.</param>
    /// <param name="discordClient">The Discord socket client.</param>
    /// <param name="moduleRegistry">The module registry.</param>
    public ModuleValidator(
        ILogger<ModuleValidator> logger,
        InteractionService interactionService,
        DiscordSocketClient discordClient,
        IModuleRegistry moduleRegistry)
    {
        _logger = logger;
        _interactionService = interactionService;
        _discordClient = discordClient;
        _moduleRegistry = moduleRegistry;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<LocalCommandRegistration>> GetLoadedCommandsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<LocalCommandRegistration> commands = ProjectTopLevelCommands();
        return Task.FromResult(commands);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CommandConflict>> ValidateCommandsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<LocalCommandRegistration> commands = ProjectTopLevelCommands();
        IReadOnlyList<CommandConflict> conflicts = FindConflicts(commands);
        return Task.FromResult(conflicts);
    }

    /// <inheritdoc/>
    public Task ValidateBeforeSyncAsync(CancellationToken cancellationToken = default)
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
            IReadOnlyList<LocalCommandRegistration> commands = ProjectTopLevelCommands();

            IEnumerable<LocalCommandRegistration> untrackedCommands = commands.Where(command => !command.IsTrackedByHost);
            // Iterate over untracked commands
            foreach (LocalCommandRegistration untrackedCommand in untrackedCommands)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.Log(LogLevel.Warning,
                        "Command '{CommandName}' ({CommandType}) in module '{ModuleName}' is not tracked.",
                        untrackedCommand.Command.Name, untrackedCommand.Command.Type, untrackedCommand.ModuleName);
                }
            }

            IReadOnlyList<CommandConflict> conflicts = FindConflicts(commands);
            // Iterate over command conflicts
            foreach (CommandConflict conflict in conflicts)
            {
                IEnumerable<String> summaries = conflict.Sources.Select(source =>
                    $"{source.ModuleName} (Assembly={source.Command.AssemblyName}, PluginId={source.PluginId ?? "Untracked"})");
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
    /// <returns>A read-only list of projected top-level local command registrations.</returns>
    private IReadOnlyList<LocalCommandRegistration> ProjectTopLevelCommands()
    {
        List<LocalCommandRegistration> results = [];
        foreach (ModuleInfo module in _interactionService.Modules)
        {
            // Skip submodules
            if (module.IsSubModule)
            {
                continue;
            }

            // Determine if the module is tracked by the providers registry
            Boolean isTracked = _moduleRegistry.IsTracked(module);
            _moduleRegistry.TryGetPluginId(module, out String? pluginId);
            String assemblyName = _moduleRegistry.TryGetModuleType(module, out Type? moduleType)
                ? moduleType.Assembly.GetName().Name ?? "Unknown"
                : "Untracked";

            if (module.IsSlashGroup &&
                !String.IsNullOrWhiteSpace(module.SlashGroupName))
            {
                List<SlashSubCommandMetadata> subCommands = module.SlashCommands
                    .Where(slashCommandInfo => !slashCommandInfo.IgnoreGroupNames)
                    .Select(slashCommandInfo => new SlashSubCommandMetadata(
                        assemblyName,
                        module.SlashGroupName,
                        slashCommandInfo.Name))
                    .ToList();

                LocalCommandRegistration registration = new()
                {
                    Command = new SlashGroupMetadata(assemblyName, module.SlashGroupName),
                    ModuleName = module.Name,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                    SubCommands = subCommands,
                };
                results.Add(registration);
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

                LocalCommandRegistration registration = new()
                {
                    Command = new SlashCommandMetadata(assemblyName, slashCommandInfo.Name),
                    ModuleName = module.Name,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                };
                results.Add(registration);
            }

            // Iterate over the module's context commands
            foreach (ContextCommandInfo contextCommandInfo in module.ContextCommands)
            {
                CommandMetadata commandMetadata = contextCommandInfo.CommandType.AsCommandType() switch
                {
                    CommandType.User => new UserCommandMetadata(assemblyName, contextCommandInfo.Name),
                    CommandType.Message => new MessageCommandMetadata(assemblyName, contextCommandInfo.Name),
                    _ => throw new NotSupportedException($"{contextCommandInfo.CommandType} is not supported"),
                };

                LocalCommandRegistration registration = new()
                {
                    Command = commandMetadata,
                    ModuleName = module.Name,
                    PluginId = pluginId,
                    IsTrackedByHost = isTracked,
                };
                results.Add(registration);
            }
        }

        return results;
    }

    /// <summary>
    /// Groups projected commands by type and case-insensitive name to identify duplicate top-level collisions.
    /// </summary>
    /// <param name="commands">The projected top-level commands to inspect.</param>
    /// <returns>A read-only list of detected <see cref="CommandConflict"/> instances.</returns>
    private static IReadOnlyList<CommandConflict> FindConflicts(IReadOnlyList<LocalCommandRegistration> commands)
    {
        List<CommandConflict> conflicts = [];

        // Group commands that have the same identifiers
        IEnumerable<IGrouping<CommandIdentifier, LocalCommandRegistration>> groups = commands
            // Group commands by command name and command type
            .GroupBy(registration => new CommandIdentifier(registration.Command.Type, registration.Command.Name.ToUpperInvariant()))
            // Filter to groups that have more than one entry (conflicting entries)
            .Where(group => group.Count() > 1);

        // Iterate over conflict groups
        foreach (IGrouping<CommandIdentifier, LocalCommandRegistration> group in groups)
        {
            // Create a snapshot of the conflicting command registration items
            List<LocalCommandRegistration> sources = [.. group];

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
