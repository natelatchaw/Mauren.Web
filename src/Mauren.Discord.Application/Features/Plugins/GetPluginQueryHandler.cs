using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <inheritdoc/>
    public class GetPluginQueryHandler : IQueryHandler<GetPluginQuery, Result<PluginManifest>>
    {
        /// <summary>
        /// The repository used to retrieve plugin metadata.
        /// </summary>
        private readonly IPluginRepository _pluginRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="GetPluginQueryHandler"/> class.
        /// </summary>
        /// <param name="pluginRepository">The plugin repository.</param>
        public GetPluginQueryHandler(IPluginRepository pluginRepository)
        {
            _pluginRepository = pluginRepository;
        }

        /// <inheritdoc/>
        async ValueTask<Result<PluginManifest>> IQueryHandler<GetPluginQuery, Result<PluginManifest>>.HandleAsync(GetPluginQuery query, CancellationToken cancellationToken)
        {
            try
            {
                // Get the metadata for the provided plugin identifier
                PluginManifest pluginManifest = await _pluginRepository.GetMetadata(query.PluginId, cancellationToken).ConfigureAwait(false);

                return Result<PluginManifest>.Success(pluginManifest);
            }
            catch (Exception exception)
            {
                return Result<PluginManifest>.Failure(exception.Message);
            }
        }
    }
}
