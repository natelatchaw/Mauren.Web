using Discord;
using Discord.Commands;
using Discord.Interactions;
using Discord.LibDave;
using Discord.LibDave.Binding;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure
{
    /// <summary>
    /// Binds Discord.Net and LibDave log events to <see cref="ILogger"/> instances.
    /// </summary>
    internal class LoggingBinderService : BackgroundService
    {
        /// <summary>
        /// The Discord socket client whose log events are forwarded.
        /// </summary>
        private readonly DiscordSocketClient _client;

        /// <summary>
        /// The Discord command service whose log events are forwarded.
        /// </summary>
        private readonly CommandService _commands;

        /// <summary>
        /// The Discord interaction service whose log events are forwarded.
        /// </summary>
        private readonly InteractionService _interactions;

        /// <summary>
        /// Logger instance for <see cref="DiscordSocketClient"/> messages.
        /// </summary>
        private readonly ILogger _clientLogger;

        /// <summary>
        /// Logger instance for <see cref="CommandService"/> messages.
        /// </summary>
        private readonly ILogger _commandLogger;

        /// <summary>
        /// Logger instance for <see cref="InteractionService"/> messages.
        /// </summary>
        private readonly ILogger _interactionsLogger;

        /// <summary>
        /// Logger instance for LibDave native log sink messages.
        /// </summary>
        private readonly ILogger _daveLogger;

        /// <summary>
        /// Completion source used to keep the background service alive until cancellation.
        /// </summary>
        private readonly TaskCompletionSource<Object> _taskCompletionSource;

        /// <summary>
        /// Initializes a new instance of <see cref="LoggingBinderService"/> and binds the LibDave log sink.
        /// </summary>
        /// <param name="loggerFactory">The factory used to create category loggers.</param>
        /// <param name="client">The Discord socket client.</param>
        /// <param name="commands">The Discord command service.</param>
        /// <param name="interactions">The Discord interaction service.</param>
        public LoggingBinderService(ILoggerFactory loggerFactory, DiscordSocketClient client,
            CommandService commands, InteractionService interactions)
        {
            _client = client;
            _clientLogger = loggerFactory.CreateLogger(client.GetType());

            _commands = commands;
            _commandLogger = loggerFactory.CreateLogger(commands.GetType());

            _interactions = interactions;
            _interactionsLogger = loggerFactory.CreateLogger(interactions.GetType());

            _taskCompletionSource = new();

            _daveLogger = loggerFactory.CreateLogger(typeof(Dave).FullName ?? "DAVE");
            Dave.SetLogSink((LoggingSeverity severity, String file, Int32 line, String message) =>
            {
                LogLevel loglevel = severity switch
                {
                    LoggingSeverity.Error => LogLevel.Error,
                    LoggingSeverity.Warning => LogLevel.Warning,
                    LoggingSeverity.Info => LogLevel.Information,
                    LoggingSeverity.Verbose => LogLevel.Trace,
                    LoggingSeverity.None => LogLevel.None,

                    _ => LogLevel.None,
                };

                _daveLogger.Log(loglevel, "{message}", message);
            });
        }

        /// <inheritdoc/>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Subscribe to events
            _client.Log += OnClientLog;
            _commands.Log += OnCommandLog;
            _interactions.Log += OnInteractionLog;

            // Register a cleanup callback for on cancellation
            using CancellationTokenRegistration register = stoppingToken.Register(() => _taskCompletionSource.TrySetResult(true));

            // Await the task completion source
            await _taskCompletionSource.Task;

            // Unsubscribe to events
            _client.Log -= OnClientLog;
            _commands.Log -= OnCommandLog;
            _interactions.Log -= OnInteractionLog;
        }

        /// <summary>
        /// Forwards log messages from <see cref="DiscordSocketClient"/> to the client logger.
        /// </summary>
        /// <param name="value">The Discord log message.</param>
        /// <returns>A completed <see cref="Task"/>.</returns>
        private Task OnClientLog(LogMessage value)
        {
            // Convert log level
            LogLevel logLevel = value.Severity.Convert();

            // If log level is disabled
            if (_clientLogger.IsEnabled(logLevel) is false)
                // Short circuit
                return Task.CompletedTask;

            if (value.Exception is Exception exception)
                // Log message
                _clientLogger.Log(logLevel, exception, "{message}", value.Message);

            else
                // Log message
                _clientLogger.Log(logLevel, "{message}", value.Message);

            // Return completed task
            return Task.CompletedTask;
        }

        /// <summary>
        /// Forwards log messages from <see cref="CommandService"/> to the command logger.
        /// </summary>
        /// <param name="value">The Discord log message.</param>
        /// <returns>A completed <see cref="Task"/>.</returns>
        private Task OnCommandLog(LogMessage value)
        {
            // Convert log level
            LogLevel logLevel = value.Severity.Convert();

            // If log level is disabled
            if (_commandLogger.IsEnabled(logLevel) is false)
                // Short circuit
                return Task.CompletedTask;

            if (value.Exception is Exception exception)
                // Log message
                _commandLogger.Log(logLevel, exception, "{message}", value.Message);

            else
                // Log message
                _commandLogger.Log(logLevel, "{message}", value.Message);

            // Return completed task
            return Task.CompletedTask;
        }

        /// <summary>
        /// Forwards log messages from <see cref="InteractionService"/> to the interactions logger.
        /// </summary>
        /// <param name="value">The Discord log message.</param>
        /// <returns>A completed <see cref="Task"/>.</returns>
        private Task OnInteractionLog(LogMessage value)
        {
            // Convert log level
            LogLevel logLevel = value.Severity.Convert();

            // If log level is disabled
            if (_interactionsLogger.IsEnabled(logLevel) is false)
                // Short circuit
                return Task.CompletedTask;

            if (value.Exception is Exception exception)
                // Log message
                _interactionsLogger.Log(logLevel, exception, "{message}", value.Message);

            else
                // Log message
                _interactionsLogger.Log(logLevel, "{message}", value.Message);

            // Return completed task
            return Task.CompletedTask;
        }
    }
}

namespace Discord
{
    /// <summary>
    /// Extension methods for converting Discord <see cref="LogSeverity"/> values to <see cref="LogLevel"/>.
    /// </summary>
    public static class LogMessageExtensions
    {
        /// <summary>
        /// Converts a Discord <see cref="LogSeverity"/> to the corresponding <see cref="LogLevel"/>.
        /// </summary>
        /// <param name="severity">The Discord log severity.</param>
        /// <returns>The equivalent <see cref="LogLevel"/>.</returns>
        public static LogLevel Convert(this LogSeverity severity) => severity switch
        {
            Discord.LogSeverity.Critical => LogLevel.Critical,
            Discord.LogSeverity.Error => LogLevel.Error,
            Discord.LogSeverity.Warning => LogLevel.Warning,
            Discord.LogSeverity.Info => LogLevel.Information,
            Discord.LogSeverity.Debug => LogLevel.Debug,
            Discord.LogSeverity.Verbose => LogLevel.Trace,

            _ => throw new NotImplementedException(),
        };
    }
}
