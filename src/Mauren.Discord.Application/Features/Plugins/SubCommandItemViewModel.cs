using System;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model representing a nested slash subcommand and its local disable state.
/// </summary>
public sealed class SubCommandItemViewModel
{
    /// <summary>
    /// Gets the subcommand identity metadata.
    /// </summary>
    public required SlashSubCommandMetadata Command { get; init; }

    /// <summary>
    /// Gets a value indicating whether the subcommand itself is disabled locally in <c>commands.json</c>.
    /// </summary>
    public required Boolean IsDisabledLocally { get; init; }

    /// <summary>
    /// Gets the optional administrative reason why the subcommand was disabled locally.
    /// </summary>
    public String? DisabledReason { get; init; }
}
