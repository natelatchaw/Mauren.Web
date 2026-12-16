using Discord;
using Mauren.Discord.Application.Abstractions.Messaging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Connection
{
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
                IGuild? guild = await _client.GetGuildAsync(command.GuildId, options: requestOptions);
                if (guild is null)
                {
                    return Result.Failure($"Guild '{command.GuildId} was not found.");
                }
                await guild.LeaveAsync(requestOptions);

                return Result.Success();
            }
            catch (Exception exception)
            {
                return Result.Failure(exception.Message);
            }
        }
    }
}
