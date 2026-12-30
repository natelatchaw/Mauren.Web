using System.Threading.Tasks;
using System.Threading;
using System;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions;

namespace Mauren.Discord.Application.Features.Configuration;

/// <inheritdoc/>
public class GetBotWorkerStatusQueryHandler : IQueryHandler<GetBotWorkerStatusQuery, Result<Boolean>>
{
    /// <summary>
    /// The controller used to query the bot worker status.
    /// </summary>
    private readonly IBotWorkerController<IBotWorker> _controller;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetBotWorkerStatusQueryHandler"/> class.
    /// </summary>
    /// <param name="controller">The bot worker controller.</param>
    public GetBotWorkerStatusQueryHandler(IBotWorkerController<IBotWorker> controller)
    {
        _controller = controller;
    }

    /// <inheritdoc/>
    ValueTask<Result<Boolean>> IQueryHandler<GetBotWorkerStatusQuery, Result<Boolean>>.HandleAsync(GetBotWorkerStatusQuery query, CancellationToken cancellationToken)
    {
        // Read the state from the abstraction
        Result<Boolean> result = Result<Boolean>.Success(_controller.IsRunning);

        return ValueTask.FromResult<Result<Boolean>>(result);
    }
}
