using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Connection;
using Microsoft.Extensions.Hosting;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure
{
    internal sealed class ConnectionStatusTracker : BackgroundService, IConnectionStatusProvider
    {
        private readonly DiscordSocketClient _client;
        private readonly Lock _lock = new();

        private DateTimeOffset? _connectedSince;
        private DateTimeOffset _lastHeartbeatAt;
        private Int32 _disconnectCount;
        private String? _lastDisconnectReason;
        

        public ConnectionStatusTracker(DiscordSocketClient client)
        {
            _client = client;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _client.Connected += OnConnected;
            _client.Disconnected += OnDisconnected;
            _client.LatencyUpdated += OnLatencyUpdated;

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException)
            {

            }
            finally
            {
                _client.Connected -= OnConnected;
                _client.Disconnected -= OnDisconnected;
                _client.LatencyUpdated -= OnLatencyUpdated;
            }
        }

        public ConnectionStatus GetStatus()
        {
            DateTimeOffset? connectedSince;
            DateTimeOffset? lastHeartbeatAt;
            Int32 disconnectCount;
            String? lastDisconnectReason;

            lock (_lock)
            {
                connectedSince = _connectedSince;
                lastHeartbeatAt = _lastHeartbeatAt;
                disconnectCount = _disconnectCount;
                lastDisconnectReason = _lastDisconnectReason;
            }

            return new ConnectionStatus
            {
                ConnectionState = _client.ConnectionState,
                LoginState = _client.LoginState,
                UserStatus = _client.Status,
                Latency = _client.Latency,
                ShardId = _client.ShardId,
                GuildCount = _client.Guilds.Count,
                BotUsername = _client.CurrentUser?.Username,
                BotId = _client.CurrentUser?.Id,
                BotAvatarUrl = _client.CurrentUser?.GetAvatarUrl(),
                ConnectedSince = connectedSince,
                LastHeartbeatAt = lastHeartbeatAt,
                DisconnectCount = disconnectCount,
                LastDisconnectReason = lastDisconnectReason,
            };
        }

        private Task OnConnected()
        {
            lock (_lock)
            {
                _connectedSince = DateTimeOffset.UtcNow;
            }
            return Task.CompletedTask;
        }

        private Task OnDisconnected(Exception exception)
        {
            lock (_lock)
            {
                _connectedSince = null;
                _disconnectCount++;
                _lastDisconnectReason = exception?.Message;
            }
            return Task.CompletedTask;
        }

        private Task OnLatencyUpdated(Int32 arg1, Int32 arg2)
        {
            lock (_lock)
            {
                _lastHeartbeatAt = DateTimeOffset.UtcNow;
            }
            return Task.CompletedTask;
        }
    }
}
