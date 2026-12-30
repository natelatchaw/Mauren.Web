using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Core;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Provides persistent storage and lookup for local command disable states and scope policies.
/// </summary>
public interface ICommandStateStore
{
    /// <summary>
    /// Determines whether the command identified by <paramref name="key"/> is disabled locally.
    /// </summary>
    /// <param name="key">The canonical command state key.</param>
    /// <returns><see langword="true"/> if disabled locally; otherwise, <see langword="false"/>.</returns>
    Boolean IsDisabled(String key);

    /// <summary>
    /// Determines whether the command or its parent slash group is disabled locally.
    /// </summary>
    /// <param name="commandMetadata">The command metadata to evaluate.</param>
    /// <returns><see langword="true"/> if the command or its parent group is disabled; otherwise, <see langword="false"/>.</returns>
    Boolean IsCommandOrParentDisabled(CommandMetadata commandMetadata);

    /// <summary>
    /// Retrieves the persisted <see cref="CommandOverrideEntry"/> for <paramref name="key"/>, if any.
    /// </summary>
    /// <param name="key">The canonical command state key.</param>
    /// <returns>The override entry if present; otherwise, <see langword="null"/>.</returns>
    CommandOverrideEntry? GetOverride(String key);

    /// <summary>
    /// Retrieves all persisted command override entries keyed by their canonical state key.
    /// </summary>
    /// <returns>A read-only dictionary of all command overrides.</returns>
    IReadOnlyDictionary<String, CommandOverrideEntry> GetAllOverrides();

    /// <summary>
    /// Sets the local disabled state for the command identified by <paramref name="key"/> and persists the change.
    /// </summary>
    /// <param name="key">The canonical command state key.</param>
    /// <param name="isDisabled">Whether the command should be disabled locally.</param>
    /// <param name="reason">An optional reason for disabling the command.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous persistence operation.</returns>
    Task SetDisabledAsync(String key, Boolean isDisabled, String? reason = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the scope policy and allowed guild identifiers for the command identified by <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The canonical command state key.</param>
    /// <param name="scopePolicy">The target scope policy.</param>
    /// <param name="allowedGuildIds">Optional guild identifiers when <paramref name="scopePolicy"/> is <see cref="CommandScopePolicy.Guild"/>.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous persistence operation.</returns>
    Task SetScopePolicyAsync(String key, CommandScopePolicy scopePolicy, IReadOnlyList<UInt64>? allowedGuildIds = null,
        CancellationToken cancellationToken = default);
}