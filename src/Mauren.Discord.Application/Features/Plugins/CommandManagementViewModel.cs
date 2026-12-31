using System;
using System.Collections.Generic;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model aggregating plugin-grouped commands, untracked commands, orphaned remote commands, and duplicate diagnostics.
/// </summary>
public sealed class CommandManagementViewModel
{
    /// <summary>
    /// Gets the loaded commands grouped by their owning plugin.
    /// </summary>
    public required IReadOnlyList<PluginCommandGroupViewModel> PluginGroups { get; init; }

    /// <summary>
    /// Gets loaded commands whose modules are not tracked by the host plugin repository.
    /// </summary>
    public required IReadOnlyList<CommandItemViewModel> UntrackedCommands { get; init; }

    /// <summary>
    /// Gets remote Discord commands that have no matching local registration.
    /// </summary>
    public required IReadOnlyList<RemoteCommandRegistration> OrphanedRemoteCommands { get; init; }

    /// <summary>
    /// Gets or sets detected local top-level command collisions that would cause Discord error <c>50035</c>.
    /// </summary>
    public required IReadOnlyList<CommandConflict> LocalCollisions { get; set; }

    /// <summary>
    /// Gets the number of commands deployed both globally and to the selected guild.
    /// </summary>
    public Int32 CrossScopeDuplicateCount { get; init; }
}