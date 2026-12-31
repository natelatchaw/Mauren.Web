using System.Threading.Tasks;
using System.Threading;
using System;
using Discord;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Connection;

/// <inheritdoc/>
public class LeaveGuildCommandHandler : ICommandHandler<LeaveGuildCommand, Result>
{
    /// <summary>
    /// The Discord client used to look up and leave guilds.
    /// </summary>
    private readonly IDiscordClient _client;

    /// <summary>
    /// Initializes a new instance of the <see cref="LeaveGuildCommandHandler"/> class.
    /// </summary>
    /// <param name="client">The Discord client.</param>
    public LeaveGuildCommandHandler(IDiscordClient client)
    {
        _client = client;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<LeaveGuildCommand, Result>.HandleAsync(LeaveGuildCommand command, CancellationToken cancellationToken)
    {
        try
        {
            RequestOptions requestOptions = new() { CancelToken = cancellationToken };
            IGuild? guild = await _client
                .GetGuildAsync(command.GuildId, options: requestOptions)
                .ConfigureAwait(false);
            if (guild is null)
            {
                return Result.Failure($"Guild '{command.GuildId} was not found.");
            }
            await guild
                .LeaveAsync(requestOptions)
                .ConfigureAwait(false);

            return Result.Success();
        }
        catch (Exception exception)
        {
            return Result.Failure(exception.Message);
        }
    }
}
