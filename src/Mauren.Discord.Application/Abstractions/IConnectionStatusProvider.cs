using Mauren.Discord.Application.Features.Connection;

namespace Mauren.Discord.Application.Abstractions
{
    /// <summary>
    /// Provides a snapshot of the current Discord client connection status.
    /// </summary>
    public interface IConnectionStatusProvider
    {
        /// <summary>
        /// Gets the current connection status of the Discord client.
        /// </summary>
        /// <returns>A <see cref="ConnectionStatus"/> snapshot.</returns>
        ConnectionStatus GetStatus();
    }
}
