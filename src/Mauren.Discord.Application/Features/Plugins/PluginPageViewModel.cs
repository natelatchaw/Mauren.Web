using System;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model representing a navigation page exposed by a plugin.
/// </summary>
public class PluginPageViewModel
{
    /// <summary>
    /// Gets the display title of the plugin page.
    /// </summary>
    public required String Title { get; init; }

    /// <summary>
    /// Gets the relative route path of the plugin page.
    /// </summary>
    public required String Path { get; init; }

    /// <summary>
    /// Gets the optional icon identifier for the plugin page.
    /// </summary>
    public String? Icon { get; init; }
}