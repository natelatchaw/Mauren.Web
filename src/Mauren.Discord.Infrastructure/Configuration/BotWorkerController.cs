using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Configuration;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure.Configuration
{
    /// <inheritdoc/>
    internal class BotWorkerController<TBotWorker> : IBotWorkerController<TBotWorker>
    {
        /// <summary>
        /// Unbounded channel for queuing worker status commands.
        /// </summary>
        private readonly Channel<SetBotWorkerStatusCommand> _channel = Channel.CreateUnbounded<SetBotWorkerStatusCommand>();

        /// <summary>
        /// Tracks whether the controlled bot worker is currently running.
        /// </summary>
        private volatile Boolean _isRunning = false;

        /// <inheritdoc/>
        Boolean IBotWorkerController<TBotWorker>.IsRunning => _isRunning;

        /// <inheritdoc/>
        async ValueTask<ValueTuple> IBotWorkerController<TBotWorker>.SendCommandAsync(SetBotWorkerStatusCommand command, CancellationToken cancellationToken)
        {
            await _channel.Writer.WriteAsync(command, cancellationToken);

            return ValueTuple.Create();
        }

        /// <summary>
        /// Submits a <see cref="SetBotWorkerStatusCommand.Resume"/> command to the channel.
        /// </summary>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
        internal async ValueTask StartAsync(CancellationToken cancellationToken)
        {
            await _channel.Writer.WriteAsync(SetBotWorkerStatusCommand.Resume, cancellationToken);
        }

        /// <summary>
        /// Updates the tracked running state of the controlled bot worker.
        /// </summary>
        /// <param name="isRunning"><see langword="true"/> if the worker is running; otherwise, <see langword="false"/>.</param>
        internal void Update(Boolean isRunning)
        {
            _isRunning = isRunning;
        }

        /// <summary>
        /// Reads all queued <see cref="SetBotWorkerStatusCommand"/> items from the channel asynchronously.
        /// </summary>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>An asynchronous stream of <see cref="SetBotWorkerStatusCommand"/> values.</returns>
        internal IAsyncEnumerable<SetBotWorkerStatusCommand> ReadAllAsync(CancellationToken cancellationToken)
        {
            return _channel.Reader.ReadAllAsync(cancellationToken);
        }
    }
}
