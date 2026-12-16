using Discord;
using System;
using System.Collections.Generic;
using System.Text;

namespace Mauren.Discord.Application.Features.Connection
{
    /// <summary>
    /// Represents a snapshot of the Discord bot's connection and gateway status.
    /// </summary>
    public sealed record ConnectionStatus
    {
        /// <summary>
        /// Gets the current gateway connection state.
        /// </summary>
        public ConnectionState ConnectionState { get; init; }

        /// <summary>
        /// Gets the current login state of the Discord client.
        /// </summary>
        public LoginState LoginState { get; init; }

        /// <summary>
        /// Gets the bot user's current online status.
        /// </summary>
        public UserStatus UserStatus { get; init; }

        /// <summary>
        /// Gets the current gateway latency in milliseconds.
        /// </summary>
        public Int32 Latency { get; init; }

        /// <summary>
        /// Gets the shard identifier for the current connection.
        /// </summary>
        public Int32 ShardId { get; init; }

        /// <summary>
        /// Gets the number of guilds the bot is currently connected to.
        /// </summary>
        public Int32 GuildCount { get; init; }

        /// <summary>
        /// Gets the bot's Discord username, if available.
        /// </summary>
        public String? BotUsername { get; init; }

        /// <summary>
        /// Gets the bot's Discord user identifier, if available.
        /// </summary>
        public UInt64? BotId { get; init; }

        /// <summary>
        /// Gets the URL of the bot's avatar image, if available.
        /// </summary>
        public String? BotAvatarUrl { get; init; }

        /// <summary>
        /// Gets the timestamp when the current connection was established, if connected.
        /// </summary>
        public DateTimeOffset? ConnectedSince { get; init; }

        /// <summary>
        /// Gets the timestamp of the last received gateway heartbeat, if any.
        /// </summary>
        public DateTimeOffset? LastHeartbeatAt { get; init; }

        /// <summary>
        /// Gets the total number of disconnections observed.
        /// </summary>
        public Int32 DisconnectCount { get; init; }

        /// <summary>
        /// Gets the reason for the most recent disconnection, if any.
        /// </summary>
        public String? LastDisconnectReason { get; init; }
    }
}
