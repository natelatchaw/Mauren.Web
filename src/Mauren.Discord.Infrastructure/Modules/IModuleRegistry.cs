using Discord.Interactions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure.Modules
{
    /// <summary>
    /// Resolves the plugin-scoped <see cref="IServiceProvider"/> associated with a registered Discord module.
    /// </summary>
    internal interface IModuleRegistry
    {
        /// <summary>
        /// Gets the <see cref="IServiceProvider"/> for the specified <paramref name="moduleInfo"/>.
        /// </summary>
        /// <param name="moduleInfo">The registered Discord module metadata.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>The <see cref="IServiceProvider"/> associated with the module.</returns>
        Task<IServiceProvider> GetServiceProviderAsync(ModuleInfo moduleInfo, CancellationToken cancellationToken = default);
    }
}
