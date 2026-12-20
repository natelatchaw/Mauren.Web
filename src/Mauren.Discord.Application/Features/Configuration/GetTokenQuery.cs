using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Configuration;

/// <summary>
/// Represents a request to retrieve the authentication token used by the Discord bot.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetTokenQuery();
