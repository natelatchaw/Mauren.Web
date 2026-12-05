using Discord;
using Mauren.Discord.Application.Abstractions.Messaging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Connection
{
    public class LeaveGuildCommandHandler : ICommandHandler<LeaveGuildCommand, Result>
    {
        private readonly IDiscordClient _client;

        public LeaveGuildCommandHandler(IDiscordClient client)
        {
            _client = client;
        }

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
