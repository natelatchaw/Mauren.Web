using Mauren.Discord.Application.Features.Connection;

namespace Mauren.Discord.Application.Abstractions
{
    public interface IConnectionStatusProvider
    {
        ConnectionStatus GetStatus();
    }
}
