using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <inheritdoc/>
    public class GetPluginsQueryHandler : IQueryHandler<GetPluginsQuery, Result<IEnumerable<PluginManifest>>>
    {
        /// <summary>
        /// The repository used to retrieve plugin metadata.
        /// </summary>
        private readonly IPluginRepository _pluginRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="GetPluginsQueryHandler"/> class.
        /// </summary>
        /// <param name="pluginRepository">The plugin repository.</param>
        public GetPluginsQueryHandler(IPluginRepository pluginRepository)
        {
            _pluginRepository = pluginRepository;
        }

        /// <inheritdoc/>
        async ValueTask<Result<IEnumerable<PluginManifest>>> IQueryHandler<GetPluginsQuery, Result<IEnumerable<PluginManifest>>>.HandleAsync(GetPluginsQuery query, CancellationToken cancellationToken)
        {
            try
            {
                // Get the metadata for all stored plugins
                IEnumerable<PluginManifest> result = await _pluginRepository.GetAllMetadata(cancellationToken).ConfigureAwait(false);

                return Result<IEnumerable<PluginManifest>>.Success(result);
            }
            catch (Exception exception)
            {
                return Result<IEnumerable<PluginManifest>>.Failure(exception.Message);
            }
        }
    }
}
