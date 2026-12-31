using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Handles <see cref="GetCommandManagementViewQuery"/> by correlating local registrations,
/// plugin manifests, persisted overrides, and live Discord REST commands.
/// </summary>
public sealed class GetCommandManagementViewQueryHandler : IQueryHandler<GetCommandManagementViewQuery, Result<CommandManagementViewModel>>
{
    /// <summary>
    /// Repository providing installed plugin manifests.
    /// </summary>
    private readonly IPluginRepository _pluginRepository;

    /// <summary>
    /// Repository providing live Discord REST command inspection.
    /// </summary>
    private readonly IModuleRepository _moduleRepository;

    /// <summary>
    /// Validator providing locally loaded command registrations and collision diagnostics.
    /// </summary>
    private readonly IModuleValidator _moduleValidator;

    /// <summary>
    /// Store providing persisted local command overrides from <c>commands.json</c>.
    /// </summary>
    private readonly ICommandStateStore _commandStateStore;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCommandManagementViewQueryHandler"/>.
    /// </summary>
    /// <param name="pluginRepository">The plugin repository.</param>
    /// <param name="moduleRepository">The module repository.</param>
    /// <param name="moduleValidator">The module validator.</param>
    /// <param name="commandStateStore">The local command state store.</param>
    public GetCommandManagementViewQueryHandler(
        IPluginRepository pluginRepository,
        IModuleRepository moduleRepository,
        IModuleValidator moduleValidator,
        ICommandStateStore commandStateStore)
    {
        _pluginRepository = pluginRepository;
        _moduleRepository = moduleRepository;
        _moduleValidator = moduleValidator;
        _commandStateStore = commandStateStore;
    }

    /// <inheritdoc/>
    async ValueTask<Result<CommandManagementViewModel>>
        IQueryHandler<GetCommandManagementViewQuery, Result<CommandManagementViewModel>>.HandleAsync(
            GetCommandManagementViewQuery query,
            CancellationToken cancellationToken)
    {
        try
        {
            CommandSnapshot snapshot = await FetchSnapshotAsync(query.GuildId, cancellationToken)
                .ConfigureAwait(false);

            IReadOnlyList<CommandItemViewModel> items = BuildCommandItems(snapshot);

            CommandManagementViewModel result = new()
            {
                PluginGroups = BuildPluginGroups(items, snapshot.Manifests),
                UntrackedCommands = items
                    .Where(item => !item.Registration.IsTrackedByHost || String.IsNullOrWhiteSpace(item.Registration.PluginId))
                    .OrderBy(item => item.Registration.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                OrphanedRemoteCommands = FindOrphanedRemoteCommands(snapshot),
                LocalCollisions = snapshot.Conflicts,
                CrossScopeDuplicateCount = items.Count(item => item.HasCrossScopeDuplicate),
            };

            return Result<CommandManagementViewModel>.Success(result);
        }
        catch (Exception exception)
        {
            return Result<CommandManagementViewModel>.Failure(exception.Message);
        }
    }

    /// <summary>
    /// Fetches all local and remote command management inputs for the requested guild scope.
    /// </summary>
    /// <param name="guildId">The optional Discord guild identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="CommandSnapshot"/> containing the fetched inputs.</returns>
    private async Task<CommandSnapshot> FetchSnapshotAsync(UInt64? guildId, CancellationToken cancellationToken)
    {
        IReadOnlyList<LocalCommandRegistration> localCommands = await _moduleValidator
            .GetLoadedCommandsAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator
            .ValidateCommandsAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<PluginManifest> manifests = await _pluginRepository
            .GetAllMetadata(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyDictionary<String, CommandOverrideEntry> overrides = _commandStateStore
            .GetAllOverrides();

        IReadOnlyList<RemoteCommandRegistration> globalRemote = await _moduleRepository
            .GetRemoteCommandsAsync(null, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<RemoteCommandRegistration> guildRemote = guildId.HasValue
            ? await _moduleRepository
                .GetRemoteCommandsAsync(guildId.Value, cancellationToken)
                .ConfigureAwait(false)
            : [];

        return new CommandSnapshot(
            localCommands,
            conflicts,
            manifests,
            overrides,
            globalRemote,
            guildRemote);
    }

    /// <summary>
    /// Projects each <see cref="LocalCommandRegistration"/> in <paramref name="snapshot"/> into a <see cref="CommandItemViewModel"/>.
    /// </summary>
    /// <param name="snapshot">The fetched command management snapshot.</param>
    /// <returns>A list of correlated command item view models.</returns>
    private static IReadOnlyList<CommandItemViewModel> BuildCommandItems(CommandSnapshot snapshot)
    {
        Dictionary<CommandKey, RemoteCommandRegistration> globalByKey = IndexRemoteByKey(snapshot.GlobalRemote);
        Dictionary<CommandKey, RemoteCommandRegistration> guildByKey = IndexRemoteByKey(snapshot.GuildRemote);

        List<CommandItemViewModel> items = new(snapshot.LocalCommands.Count);
        foreach (LocalCommandRegistration local in snapshot.LocalCommands)
        {
            CommandKey key = ((ICommandRegistration)local).Key;
            String stateKey = CommandStateKey.For(local.Command);

            snapshot.Overrides.TryGetValue(stateKey, out CommandOverrideEntry? overrideEntry);
            globalByKey.TryGetValue(key, out RemoteCommandRegistration? globalRemote);
            guildByKey.TryGetValue(key, out RemoteCommandRegistration? guildRemote);

            List<SubCommandItemViewModel> subCommands = local.SubCommands
                .Select(subCommand =>
                {
                    String subKey = CommandStateKey.For(subCommand);
                    snapshot.Overrides.TryGetValue(subKey, out CommandOverrideEntry? subOverride);

                    return new SubCommandItemViewModel
                    {
                        Command = subCommand,
                        IsDisabledLocally = subOverride?.IsDisabledLocally ?? false,
                        DisabledReason = subOverride?.DisabledReason,
                    };
                })
                .OrderBy(subCommand => subCommand.Command.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            items.Add(new CommandItemViewModel
            {
                Registration = local,
                IsDisabledLocally = overrideEntry?.IsDisabledLocally ?? false,
                DisabledReason = overrideEntry?.DisabledReason,
                GlobalRemoteRegistration = globalRemote,
                GuildRemoteRegistration = guildRemote,
                SubCommands = subCommands,
            });
        }

        return items;
    }

    /// <summary>
    /// Groups tracked command items under their owning plugin manifest.
    /// </summary>
    /// <param name="items">All correlated command item view models.</param>
    /// <param name="manifests">The installed plugin manifests.</param>
    /// <returns>Plugin-grouped command view models ordered by plugin name.</returns>
    private static IReadOnlyList<PluginCommandGroupViewModel> BuildPluginGroups(
        IReadOnlyList<CommandItemViewModel> items,
        IEnumerable<PluginManifest> manifests)
    {
        Dictionary<String, PluginManifest> manifestsById = manifests
            .ToDictionary(manifest => manifest.Id, StringComparer.Ordinal);

        return items
            .Where(item => item.Registration.IsTrackedByHost && !String.IsNullOrWhiteSpace(item.Registration.PluginId))
            .GroupBy(item => item.Registration.PluginId!, StringComparer.Ordinal)
            .Select(group =>
            {
                manifestsById.TryGetValue(group.Key, out PluginManifest? manifest);

                return new PluginCommandGroupViewModel
                {
                    PluginId = group.Key,
                    PluginName = manifest?.Metadata?.Name ?? group.Key,
                    Version = manifest?.Metadata?.Version,
                    Commands = group
                        .OrderBy(item => item.Registration.Name, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                };
            })
            .OrderBy(group => group.PluginName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Finds remote Discord commands that have no matching local command registration.
    /// </summary>
    /// <param name="snapshot">The fetched command management snapshot.</param>
    /// <returns>Orphaned remote command registrations ordered by name.</returns>
    private static IReadOnlyList<RemoteCommandRegistration> FindOrphanedRemoteCommands(CommandSnapshot snapshot)
    {
        HashSet<CommandKey> localKeys = snapshot.LocalCommands
            .Select(local => ((ICommandRegistration)local).Key)
            .ToHashSet();

        return snapshot.GlobalRemote
            .Concat(snapshot.GuildRemote)
            .Where(remote => !localKeys.Contains(((ICommandRegistration)remote).Key))
            .OrderBy(remote => remote.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Indexes remote command registrations by their case-insensitive <see cref="CommandKey"/>.
    /// </summary>
    /// <param name="registrations">The remote registrations to index.</param>
    /// <returns>A dictionary mapping each <see cref="CommandKey"/> to its first remote registration.</returns>
    private static Dictionary<CommandKey, RemoteCommandRegistration> IndexRemoteByKey(
        IReadOnlyList<RemoteCommandRegistration> registrations)
    {
        return registrations
            .GroupBy(registration => ((ICommandRegistration)registration).Key)
            .ToDictionary(group => group.Key, group => group.First());
    }

    /// <summary>
    /// Immutable snapshot of local and remote command inputs for a single query execution.
    /// </summary>
    /// <param name="LocalCommands">Locally loaded command registrations.</param>
    /// <param name="Conflicts">Detected local top-level command collisions.</param>
    /// <param name="Manifests">Installed plugin manifests.</param>
    /// <param name="Overrides">Persisted local command overrides.</param>
    /// <param name="GlobalRemote">Remote commands registered globally on Discord.</param>
    /// <param name="GuildRemote">Remote commands registered on the selected Discord guild.</param>
    private sealed record CommandSnapshot(
        IReadOnlyList<LocalCommandRegistration> LocalCommands,
        IReadOnlyList<CommandConflict> Conflicts,
        IEnumerable<PluginManifest> Manifests,
        IReadOnlyDictionary<String, CommandOverrideEntry> Overrides,
        IReadOnlyList<RemoteCommandRegistration> GlobalRemote,
        IReadOnlyList<RemoteCommandRegistration> GuildRemote);
}
