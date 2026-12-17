using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins;

/// <inheritdoc/>
public class UploadPluginCommandHandler : ICommandHandler<UploadPluginCommand, Result>
{
    /// <summary>
    /// The repository used to load extracted plugins.
    /// </summary>
    private readonly IPluginRepository _pluginRepository;

    /// <summary>
    /// The archive manager used to extract and clean up plugin archives.
    /// </summary>
    private readonly IPluginArchiveManager _pluginArchiveManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="UploadPluginCommandHandler"/> class.
    /// </summary>
    /// <param name="pluginRepository">The plugin repository.</param>
    /// <param name="pluginArchiveManager">The plugin archive manager.</param>
    public UploadPluginCommandHandler(IPluginRepository pluginRepository, IPluginArchiveManager pluginArchiveManager)
    {
        _pluginRepository = pluginRepository;
        _pluginArchiveManager = pluginArchiveManager;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<UploadPluginCommand, Result>.HandleAsync(UploadPluginCommand command, CancellationToken cancellationToken)
    {
        String? subpath = null;
        List<String> unloadedSubpaths = [];

        try
        {
            // Extract the zip stream via the plugin archive manager
            subpath = await _pluginArchiveManager
                .ExtractArchiveAsync(command.FileStream, cancellationToken)
                .ConfigureAwait(false);

            // Find all conflicting subpaths
            IReadOnlyList<String> conflictingSubpaths = await _pluginRepository
                .FindConflictingSubpathsAsync(subpath, cancellationToken)
                .ConfigureAwait(false);

            // Iterate over found conflicting subpaths
            foreach (String conflictingSubpath in conflictingSubpaths)
            {
                // Unload the conflicting subpath
                await _pluginRepository
                    .UnloadAsync(conflictingSubpath, cancellationToken)
                    .ConfigureAwait(false);
                // Add the unloaded conflicting subpath to the list of unloaded subpaths
                unloadedSubpaths.Add(conflictingSubpath);
            }

            // Load the extracted subpath via the plugin repository
            await _pluginRepository
                .LoadAsync(subpath, cancellationToken)
                .ConfigureAwait(false);

            // Best-effort cleanup of replaced plugin directories (never roll back a successful load)
            foreach (String unloadedSubpath in unloadedSubpaths)
            {
                try
                {
                    await _pluginArchiveManager
                        .DeleteArchiveAsync(unloadedSubpath, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort cleanup; startup sweep handles any leftover tombstones
                }
            }

            return Result.Success();
        }
        catch (Exception exception)
        {
            // Roll back any previously unloaded plugins if the new upload failed to load
            foreach (String unloadedSubpath in unloadedSubpaths)
            {
                try
                {
                    // Reload the unloaded plugin subpath
                    await _pluginRepository
                        .LoadAsync(unloadedSubpath, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort rollback
                }
            }

            // If the subpath is not null/whitespace
            if (!String.IsNullOrWhiteSpace(subpath))
            {
                // Try to clean up the extracted zip stream
                try
                {
                    // Delete the extracted archive directory
                    await _pluginArchiveManager
                        .DeleteArchiveAsync(subpath, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort cleanup
                }
            }

            return Result.Failure(exception.Message);
        }
    }
}
