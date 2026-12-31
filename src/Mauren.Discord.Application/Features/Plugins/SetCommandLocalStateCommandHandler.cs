using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Handles <see cref="SetCommandLocalStateCommand"/> by updating the local disabled state in <see cref="ICommandStateStore"/>.
/// </summary>
public sealed class SetCommandLocalStateCommandHandler : ICommandHandler<SetCommandLocalStateCommand, Result>
{
    /// <summary>
    /// Store persisting local command overrides.
    /// </summary>
    private readonly ICommandStateStore _commandStateStore;

    /// <summary>
    /// Initializes a new instance of <see cref="SetCommandLocalStateCommandHandler"/>.
    /// </summary>
    /// <param name="commandStateStore">The local command state store.</param>
    public SetCommandLocalStateCommandHandler(ICommandStateStore commandStateStore)
    {
        _commandStateStore = commandStateStore;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<SetCommandLocalStateCommand, Result>.HandleAsync(
        SetCommandLocalStateCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await _commandStateStore
                .SetDisabledAsync(command.Key, command.IsDisabled, command.Reason, cancellationToken)
                .ConfigureAwait(false);

            return Result.Success();
        }
        catch (Exception exception)
        {
            return Result.Failure(exception.Message);
        }
    }
}
