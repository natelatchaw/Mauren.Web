using System;
using System.Collections.Generic;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Persists local administrative overrides for a single Discord command or subcommand.
/// </summary>
public sealed class CommandOverrideEntry
{
    /// <summary>
    /// Gets or sets a value indicating whether the command is disabled locally.
    /// </summary>
    public Boolean IsDisabledLocally { get; set; }

    /// <summary>
    /// Gets or sets the optional administrative reason why the command was disabled.
    /// </summary>
    public String? DisabledReason { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the command was disabled, if applicable.
    /// </summary>
    public DateTimeOffset? DisabledAt { get; set; }

    /// <summary>
    /// Gets or sets the configured scope policy for deploying this command.
    /// </summary>
    public CommandScopePolicy? ScopePolicy { get; set; } = CommandScopePolicy.Unspecified;

    /// <summary>
    /// Gets or sets the guild identifiers allowed when <see cref="ScopePolicy"/> is <see cref="CommandScopePolicy.Guild"/>.
    /// </summary>
    public List<UInt64> AllowedGuildIds { get; set; } = [];
}
