using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Persists and queries local command disable states and scope policies via <see cref="IOptionsProvider{TOptions}"/>.
/// </summary>
internal sealed class CommandStateStore : ICommandStateStore
{
    /// <summary>
    /// Options provider backing atomic reads and writes to <c>commands.json</c>.
    /// </summary>
    private readonly IOptionsProvider<CommandManagementOptions> _optionsProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="CommandStateStore"/>.
    /// </summary>
    /// <param name="optionsProvider">The options provider for <see cref="CommandManagementOptions"/>.</param>
    public CommandStateStore(IOptionsProvider<CommandManagementOptions> optionsProvider)
    {
        _optionsProvider = optionsProvider;
    }

    /// <inheritdoc/>
    Boolean ICommandStateStore.IsDisabled(String key)
    {
        return _optionsProvider.Current.Commands.TryGetValue(key, out CommandOverrideEntry? entry) &&
               entry.IsDisabledLocally;
    }

    /// <inheritdoc/>
    Boolean ICommandStateStore.IsCommandOrParentDisabled(CommandMetadata commandMetadata)
    {
        String commandKey = CommandStateKey
            .ForCommand(commandMetadata);
        if ((this as ICommandStateStore).IsDisabled(commandKey))
        {
            return true;
        }

        if (String.IsNullOrWhiteSpace(commandMetadata.SubCommandName))
        {
            return false;
        }

        String subcommandKey = CommandStateKey
            .ForSubcommand(commandMetadata);
        if ((this as ICommandStateStore).IsDisabled(subcommandKey))
        {
            return true;
        }

        return false;
    }

    /// <inheritdoc/>
    CommandOverrideEntry? ICommandStateStore.GetOverride(String key)
    {
        return _optionsProvider.Current.Commands.GetValueOrDefault(key);
    }

    /// <inheritdoc/>
    IReadOnlyDictionary<String, CommandOverrideEntry> ICommandStateStore.GetAllOverrides()
    {
        return _optionsProvider.Current.Commands;
    }

    /// <inheritdoc/>
    async Task ICommandStateStore.SetDisabledAsync(String key, Boolean isDisabled, String? reason,
        CancellationToken cancellationToken)
    {
        await _optionsProvider
            .UpdateAsync(options =>
            {
                if (!options.Commands.TryGetValue(key, out CommandOverrideEntry? entry))
                {
                    entry = new CommandOverrideEntry();
                    options.Commands.Add(key, entry);
                }

                entry.IsDisabledLocally = isDisabled;
                entry.DisabledReason = isDisabled ? reason : null;
                entry.DisabledAt = isDisabled ? DateTimeOffset.UtcNow : null;
            }, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    async Task ICommandStateStore.SetScopePolicyAsync(String key, CommandScopePolicy scopePolicy,
        IReadOnlyList<UInt64>? allowedGuildIds, CancellationToken cancellationToken)
    {
        await _optionsProvider
            .UpdateAsync(options =>
            {
                if (!options.Commands.TryGetValue(key, out CommandOverrideEntry? entry))
                {
                    entry = new CommandOverrideEntry();
                    options.Commands.Add(key, entry);
                }

                entry.ScopePolicy = scopePolicy;
                entry.AllowedGuildIds = allowedGuildIds switch
                {
                    not null => [.. allowedGuildIds],
                    null => [],
                };
            }, cancellationToken)
            .ConfigureAwait(false);
    }
}