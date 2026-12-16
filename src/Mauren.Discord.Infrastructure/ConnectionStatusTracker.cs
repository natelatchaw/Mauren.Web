using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Connection;
using Microsoft.Extensions.Hosting;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure
{
    /// <summary>
    /// Tracks Discord socket connection state, heartbeat latency, and disconnect history.
    /// </summary>
    internal sealed class ConnectionStatusTracker : BackgroundService, IConnectionStatusProvider
    {
        /// <summary>
        /// The Discord socket client whose connection events and state are observed.
        /// </summary>
        private readonly DiscordSocketClient _client;

        /// <summary>
        /// Synchronization lock protecting mutable connection state fields.
        /// </summary>
        private readonly Lock _lock = new();

        /// <summary>
        /// Timestamp when the client most recently connected, or <see langword="null"/> if disconnected.
        /// </summary>
        private DateTimeOffset? _connectedSince;

        /// <summary>
        /// Timestamp of the most recent heartbeat latency update.
        /// </summary>
        private DateTimeOffset _lastHeartbeatAt;

        /// <summary>
        /// Total number of disconnect events observed since startup.
        /// </summary>
        private Int32 _disconnectCount;

        /// <summary>
        /// Exception message from the most recent disconnect event, if any.
        /// </summary>
        private String? _lastDisconnectReason;

        /// <summary>
        /// Initializes a new instance of <see cref="ConnectionStatusTracker"/>.
        /// </summary>
        /// <param name="client">The Discord socket client to monitor.</param>
        public ConnectionStatusTracker(DiscordSocketClient client)
        {
            _client = client;
        }

        /// <inheritdoc/>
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

        /// <inheritdoc/>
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

        /// <summary>
        /// Records the UTC timestamp when the Discord client connects.
        /// </summary>
        /// <returns>A completed <see cref="Task"/>.</returns>
        private Task OnConnected()
        {
            lock (_lock)
            {
                _connectedSince = DateTimeOffset.UtcNow;
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Clears the connection timestamp and records disconnect count and reason.
        /// </summary>
        /// <param name="exception">The exception that caused the disconnect, if any.</param>
        /// <returns>A completed <see cref="Task"/>.</returns>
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

        /// <summary>
        /// Updates the last heartbeat timestamp when latency is updated.
        /// </summary>
        /// <param name="arg1">The previous latency in milliseconds.</param>
        /// <param name="arg2">The updated latency in milliseconds.</param>
        /// <returns>A completed <see cref="Task"/>.</returns>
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
