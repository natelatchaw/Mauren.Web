using System;

namespace Mauren.Discord.Application.Features.Connection
{
    /// <summary>
    /// Represents a command instructing the bot to leave a Discord guild.
    /// </summary>
    /// <param name="GuildId">The unique identifier of the guild to leave.</param>
    public record LeaveGuildCommand(UInt64 GuildId);
}
