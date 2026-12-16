using System;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <summary>
    /// Represents a query to retrieve metadata for a specific plugin.
    /// </summary>
    /// <param name="PluginId">The unique identifier of the plugin.</param>
    public record GetPluginQuery(String PluginId);
}
