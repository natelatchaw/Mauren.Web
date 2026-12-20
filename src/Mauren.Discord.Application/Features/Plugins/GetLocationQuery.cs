using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a request to retrieve the location of the plugins directory.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetLocationQuery();
