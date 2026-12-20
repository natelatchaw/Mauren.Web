using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a query to retrieve metadata for a specific plugin.
/// </summary>
/// <param name="PluginId">The unique identifier of the plugin.</param>
[AuthorizePolicy(Policies.Administrator)]
public record GetPluginQuery(String PluginId);
