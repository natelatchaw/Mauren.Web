using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Connection
{
    /// <inheritdoc/>
    public class GetConnectionStatusQueryHandler : IQueryHandler<GetConnectionStatusQuery, Result<ConnectionStatus>>
    {
        /// <summary>
        /// The provider used to retrieve the current connection status.
        /// </summary>
        private readonly IConnectionStatusProvider _provider;

        /// <summary>
        /// Initializes a new instance of the <see cref="GetConnectionStatusQueryHandler"/> class.
        /// </summary>
        /// <param name="provider">The connection status provider.</param>
        public GetConnectionStatusQueryHandler(IConnectionStatusProvider provider)
        {
            _provider = provider;
        }

        /// <inheritdoc/>
        ValueTask<Result<ConnectionStatus>> IQueryHandler<GetConnectionStatusQuery, Result<ConnectionStatus>>.HandleAsync(GetConnectionStatusQuery query, CancellationToken cancellationToken)
        {
            ConnectionStatus connectionStatus = _provider.GetStatus();
            Result<ConnectionStatus> result = Result<ConnectionStatus>.Success(connectionStatus);

            return ValueTask.FromResult(result);
        }
    }
}
