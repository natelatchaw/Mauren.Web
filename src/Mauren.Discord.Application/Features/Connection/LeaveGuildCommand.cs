using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Connection;

/// <summary>
/// Represents a command instructing the bot to leave a Discord guild.
/// </summary>
/// <param name="GuildId">The unique identifier of the guild to leave.</param>
[AuthorizePolicy(Policies.Administrator)]
public record LeaveGuildCommand(UInt64 GuildId);
