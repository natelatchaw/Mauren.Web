using System.Threading.Tasks;
using System.Threading;
using System;
using Mauren.Discord.Application.Features.Configuration;

namespace Mauren.Discord.Application.Abstractions;

/// <summary>
/// Controls and queries the execution state of a bot worker background service.
/// </summary>
/// <typeparam name="TBackgroundService">The marker or service type representing the bot worker.</typeparam>
public interface IBotWorkerController<TBackgroundService>
{
    /// <summary>
    /// Gets a value indicating whether the bot worker is currently running.
    /// </summary>
    Boolean IsRunning { get; }

    /// <summary>
    /// Sends a status control command to the bot worker asynchronously.
    /// </summary>
    /// <param name="command">The status command to send.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="ValueTask{TResult}"/> representing the asynchronous command operation.</returns>
    ValueTask<ValueTuple> SendCommandAsync(SetBotWorkerStatusCommand command, CancellationToken cancellationToken = default);
}
