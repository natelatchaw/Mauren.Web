using System;
using System.Collections.Generic;
using System.Text;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a command to unload and delete an installed plugin.
/// </summary>
/// <param name="PluginId">The unique identifier of the plugin to remove.</param>
[AuthorizePolicy(Policies.Administrator)]
public record RemovePluginCommand(String PluginId);
