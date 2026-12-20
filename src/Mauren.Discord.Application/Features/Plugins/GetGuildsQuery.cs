using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a query to retrieve all Discord guilds available to plugins.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetGuildsQuery();
