using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Query to retrieve the correlated command management view for the optional <paramref name="GuildId"/> scope.
/// </summary>
/// <param name="GuildId">The optional Discord guild identifier, or <see langword="null"/> for global-only remote inspection.</param>
[AuthorizePolicy(Policies.Administrator)]
public record GetCommandManagementViewQuery(UInt64? GuildId);