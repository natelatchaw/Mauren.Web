using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Connection;

/// <summary>
/// Represents a query to retrieve all Discord guilds the bot is connected to.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetGuildsQuery();
