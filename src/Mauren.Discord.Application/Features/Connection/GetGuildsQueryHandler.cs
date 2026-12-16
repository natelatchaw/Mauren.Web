using Discord;
using Mauren.Discord.Application.Abstractions.Messaging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Connection
{
    /// <inheritdoc/>
    public class GetGuildsQueryHandler : IQueryHandler<GetGuildsQuery, Result<IEnumerable<IGuild>>>
    {
        /// <summary>
        /// The Discord client used to retrieve connected guilds.
        /// </summary>
        private readonly IDiscordClient _client;

        /// <summary>
        /// Initializes a new instance of the <see cref="GetGuildsQueryHandler"/> class.
        /// </summary>
        /// <param name="client">The Discord client.</param>
        public GetGuildsQueryHandler(IDiscordClient client)
        {
            _client = client;
        }

        /// <inheritdoc/>
        async ValueTask<Result<IEnumerable<IGuild>>> IQueryHandler<GetGuildsQuery, Result<IEnumerable<IGuild>>>.HandleAsync(GetGuildsQuery query, CancellationToken cancellationToken)
        {
            try
            {
                IReadOnlyCollection<IGuild> results = await _client.GetGuildsAsync(CacheMode.AllowDownload);

                return Result<IEnumerable<IGuild>>.Success(results);
            }
            catch (Exception exception)
            {
                return Result<IEnumerable<IGuild>>.Failure(exception.Message);
            }
        }
    }
}
