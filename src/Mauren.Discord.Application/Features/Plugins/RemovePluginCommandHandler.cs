using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <inheritdoc/>
    public class RemovePluginCommandHandler : ICommandHandler<RemovePluginCommand, Result>
    {
        /// <summary>
        /// The repository used to look up and unload plugins.
        /// </summary>
        private readonly IPluginRepository _pluginRepository;

        /// <summary>
        /// The archive manager used to delete extracted plugin files.
        /// </summary>
        private readonly IPluginArchiveManager _pluginArchiveManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="RemovePluginCommandHandler"/> class.
        /// </summary>
        /// <param name="pluginRepository">The plugin repository.</param>
        /// <param name="pluginArchiveManager">The plugin archive manager.</param>
        public RemovePluginCommandHandler(IPluginRepository pluginRepository, IPluginArchiveManager pluginArchiveManager)
        {
            _pluginRepository = pluginRepository;
            _pluginArchiveManager = pluginArchiveManager;
        }

        /// <inheritdoc/>
        async ValueTask<Result> ICommandHandler<RemovePluginCommand, Result>.HandleAsync(RemovePluginCommand command, CancellationToken cancellationToken)
        {
            try
            {
                // Get the metadata for the provided plugin identifier
                PluginManifest pluginManifest = await _pluginRepository.GetMetadata(command.PluginId, cancellationToken).ConfigureAwait(false);

                // If the metadata's subpath is invalid
                if (String.IsNullOrWhiteSpace(pluginManifest.Subpath))
                    throw new InvalidOperationException($"Could not determine subpath for plugin '{pluginManifest.Id}'");

                // Unload the plugin via the metadata's subpath
                await _pluginRepository.UnloadAsync(pluginManifest.Subpath, cancellationToken).ConfigureAwait(false);

                // Delete the plugin via the metadata's subpath
                await _pluginArchiveManager.DeleteArchiveAsync(pluginManifest.Subpath, cancellationToken).ConfigureAwait(false);

                return Result.Success();
            }
            catch (Exception exception)
            {
                return Result.Failure(exception.Message);
            }
        }
    }
}
