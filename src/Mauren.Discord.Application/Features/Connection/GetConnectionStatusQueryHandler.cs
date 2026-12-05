using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Connection
{
    public class GetConnectionStatusQueryHandler : IQueryHandler<GetConnectionStatusQuery, Result<ConnectionStatus>>
    {
        private readonly IConnectionStatusProvider _provider;

        public GetConnectionStatusQueryHandler(IConnectionStatusProvider provider)
        {
            _provider = provider;
        }

        ValueTask<Result<ConnectionStatus>> IQueryHandler<GetConnectionStatusQuery, Result<ConnectionStatus>>.HandleAsync(GetConnectionStatusQuery query, CancellationToken cancellationToken)
        {
            ConnectionStatus connectionStatus = _provider.GetStatus();
            Result<ConnectionStatus> result = Result<ConnectionStatus>.Success(connectionStatus);

            return ValueTask.FromResult(result);
        }
    }
}
