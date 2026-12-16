using System;
using System.Collections.Generic;
using System.Text;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <summary>
    /// Represents a command to unload and delete an installed plugin.
    /// </summary>
    /// <param name="PluginId">The unique identifier of the plugin to remove.</param>
    public record RemovePluginCommand(String PluginId);
}
