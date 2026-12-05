using Discord;
using System;
using System.Collections.Generic;
using System.Text;

namespace Mauren.Discord.Application.Features.Connection
{
    public sealed record ConnectionStatus
    {
        public ConnectionState ConnectionState { get; init; }
        public LoginState LoginState { get; init; }
        public UserStatus UserStatus { get; init; }
        public Int32 Latency { get; init; }
        public Int32 ShardId { get; init; }
        public Int32 GuildCount { get; init; }
        public String? BotUsername { get; init; }
        public UInt64? BotId { get; init; }
        public String? BotAvatarUrl { get; init; }
        public DateTimeOffset? ConnectedSince { get; init; }
        public DateTimeOffset? LastHeartbeatAt { get; init; }
        public Int32 DisconnectCount { get; init; }
        public String? LastDisconnectReason { get; init; }
    }
}
