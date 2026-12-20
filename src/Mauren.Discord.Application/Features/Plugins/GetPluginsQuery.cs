using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a query to retrieve metadata for all loaded plugins.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetPluginsQuery();
