using System;
using System.Collections.Generic;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model grouping loaded commands under their owning plugin manifest.
/// </summary>
public sealed class PluginCommandGroupViewModel
{
    /// <summary>
    /// Gets the unique plugin identifier.
    /// </summary>
    public required String PluginId { get; init; }

    /// <summary>
    /// Gets the display name of the plugin.
    /// </summary>
    public required String PluginName { get; init; }

    /// <summary>
    /// Gets the plugin version, if specified in its manifest.
    /// </summary>
    public Version? Version { get; init; }

    /// <summary>
    /// Gets the commands belonging to this plugin.
    /// </summary>
    public required IReadOnlyList<CommandItemViewModel> Commands { get; init; }
}