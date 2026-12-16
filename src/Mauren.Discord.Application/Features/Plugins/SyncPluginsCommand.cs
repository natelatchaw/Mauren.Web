using System;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <summary>
    /// Represents a command to synchronize loaded plugin interaction commands with Discord.
    /// </summary>
    /// <param name="GuildId">The optional guild identifier to scope command synchronization; <see langword="null"/> for global sync.</param>
    public record SyncPluginsCommand(UInt64? GuildId = default);
}
