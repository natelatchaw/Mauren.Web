using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using Mauren.Extensions.Plugins;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace Mauren.Discord.Infrastructure.Plugins;

/// <summary>
/// Manages plugin assembly discovery, loading, unloading, and metadata retrieval.
/// </summary>
/// <typeparam name="TContract">The plugin contract type.</typeparam>
internal class PluginRepository<TContract> : IPluginRepository<TContract>
{
    /// <summary>
    /// Logger instance for plugin lifecycle diagnostics.
    /// </summary>
    private readonly ILogger<PluginRepository<TContract>> _logger;

    /// <summary>
    /// Factory providing the file provider rooted at the plugins directory.
    /// </summary>
    private readonly IPluginFileProviderFactory _fileProviderFactory;

    /// <summary>
    /// Underlying plugin loader managing isolated assembly load contexts.
    /// </summary>
    private readonly IPluginLoader<TContract> _pluginLoader;

    /// <summary>
    /// Parser responsible for reading <c>plugin.json</c> and resolving icon URIs.
    /// </summary>
    private readonly IManifestParser _manifestParser;

    /// <summary>
    /// Thread-safe registry mapping loaded plugin files to their registrations.
    /// </summary>
    private readonly ConcurrentDictionary<IFileInfo, PluginRegistration> _registry;

    /// <summary>
    /// Initializes a new instance of <see cref="PluginRepository{TContract}"/>.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="fileProviderFactory">The plugin file provider factory.</param>
    /// <param name="pluginLoader">The plugin loader.</param>
    /// <param name="manifestParser">The manifest parser.</param>
    public PluginRepository(ILogger<PluginRepository<TContract>> logger, IPluginFileProviderFactory fileProviderFactory,
        IPluginLoader<TContract> pluginLoader, IManifestParser manifestParser)
    {
        _logger = logger;
        _fileProviderFactory = fileProviderFactory;
        _pluginLoader = pluginLoader;
        _manifestParser = manifestParser;

        _registry = new ConcurrentDictionary<IFileInfo, PluginRegistration>();
    }

    /// <inheritdoc/>
    async Task IPluginRepository.LoadAsync(String subpath, CancellationToken cancellationToken)
    {
        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Enumerate the directory at the provided subpath
        IDirectoryContents contents = fileProvider.GetDirectoryContents(subpath);

        // Enumerate all DLL files in the provided directory
        IEnumerable<IFileInfo> files = contents
            // Filter to non-directory items
            .Where(fileInfo => fileInfo.IsDirectory is false)
            // Filter to files that have an extension
            .Where(fileInfo => fileInfo.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));

        // Iterate over enumerated files
        foreach (IFileInfo file in files)
        {
            try
            {
                // Load the file as a plugin and retrieve the plugin context identifier
                String pluginId = await _pluginLoader.LoadAsync(file, cancellationToken).ConfigureAwait(false);

                // Create a new registration for the loaded plugin
                PluginRegistration registration = new() { Id = pluginId, Subpath = subpath, FileInfo = file };

                // Try to add the plugin registration by its file info
                _registry.TryAdd(file, registration);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Load failed for file '{file}'", file.Name);
            }
        }
    }

    /// <inheritdoc/>
    async Task IPluginRepository.UnloadAsync(String subpath, CancellationToken cancellationToken)
    {
        // Enumerate all registered files that match the provided subpath
        IEnumerable<IFileInfo> files = _registry
            // Filter to entries where the plugin registration's subpath matches the provided subpath
            .Where(entry => entry.Value.Subpath.Equals(subpath, StringComparison.OrdinalIgnoreCase))
            // Map each entry to its key
            .Select(entry => entry.Key);

        // Iterate over enumerated files
        foreach (IFileInfo file in files)
        {
            try
            {
                // Remove the entry from the registry using its exact key
                if (!_registry.TryRemove(file, out PluginRegistration? registration)) continue;

                // If the found plugin registration's identifier is null, skip it
                if (registration.Id is not { } pluginId) continue;

                // Unload the plugin context by its identifier
                await _pluginLoader.UnloadAsync(pluginId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Unload failed for registration file '{file}'",
                        file.Name);
            }
        }
    }

    /// <inheritdoc/>
    async Task IPluginRepository.InitializeAsync(CancellationToken cancellationToken)
    {
        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Enumerate the root directory
        IDirectoryContents contents = fileProvider.GetDirectoryContents(String.Empty);

        // Get the concrete implementation as the interface
        IPluginRepository pluginRepository = this;

        // Load any plugins sitting directly in the root folder (subpath = "")
        await pluginRepository.LoadAsync(String.Empty, cancellationToken).ConfigureAwait(false);

        // Iterate over all subdirectories (where extracted plugins live)
        IEnumerable<IFileInfo> directories = contents.Where(fileInfo => fileInfo.IsDirectory);

        // Iterate over the collection of subdirectories
        foreach (IFileInfo directory in directories)
        {
            try
            {
                // Load the plugins found inside the subdirectory using its folder name as the subpath
                await pluginRepository.LoadAsync(directory.Name, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Failed to initialize plugins in subdirectory '{directory}'", directory.Name);
            }
        }
    }

    /// <inheritdoc/>
    async Task IPluginRepository.UnloadAllAsync(CancellationToken cancellationToken)
    {
        // Iterate over the collection of registered files
        foreach (IFileInfo file in _registry.Keys)
        {
            try
            {
                // Try to remove the plugin registration by its file info
                _registry.TryRemove(file, out PluginRegistration? registration);

                // If the found plugin registration's identifier is null, skip it
                if (registration?.Id is not { } pluginId) continue;

                // Unload the plugin context by its identifier
                await _pluginLoader.UnloadAsync(pluginId, cancellationToken);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Unload failed for file '{file}'", file.Name);
            }
        }
    }

    /// <inheritdoc/>
    async Task<PluginManifest> IPluginRepository.GetMetadata(String pluginId, CancellationToken cancellationToken)
    {
        // Query for the entry matching the provided plugin context identifier
        KeyValuePair<IFileInfo, PluginRegistration>? entry = _registry
            .Where(entry => entry.Value.Id.Equals(pluginId))
            .Cast<KeyValuePair<IFileInfo, PluginRegistration>?>()
            .SingleOrDefault();

        // If the entry was missing or invalid
        if (!entry.HasValue)
            throw new InvalidOperationException($"Lookup failed for plugin '{pluginId}'");

        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Get the plugin registration from the entry
        PluginRegistration registration = entry.Value.Value;

        // If the entry's subpath is null/empty
        if (String.IsNullOrWhiteSpace(registration.Subpath))
            throw new InvalidOperationException($"Invalid subpath provided for plugin '{pluginId}'");

        // Parse the manifest's metadata
        PluginMetadata? manifest = await _manifestParser
            .ParseMetadataAsync(fileProvider, registration.Subpath, cancellationToken)
            .ConfigureAwait(false);

        return new PluginManifest
        {
            Id = registration.Id,
            Subpath = registration.Subpath,
            Metadata = manifest,
        };
    }

    /// <inheritdoc/>
    async Task<IEnumerable<PluginManifest>> IPluginRepository.GetAllMetadata(CancellationToken cancellationToken)
    {
        // Construct a collection to store retrieved plugin metadata
        IList<PluginManifest> results = [];

        // Iterate over the stored registry values
        foreach (PluginRegistration registration in _registry.Values)
        {
            // If the registration does not contain the plugin context identifier, skip it
            if (registration.Id is not { } pluginId) continue;

            try
            {
                // Get the concrete implementation as the interface
                IPluginRepository pluginRepository = this;

                // Delegate to the singular metadata retrieval method
                PluginManifest pluginManifest = await pluginRepository.GetMetadata(pluginId, cancellationToken).ConfigureAwait(false);
                // Add the retrieved metadata to the collection
                results.Add(pluginManifest);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Failed to retrieve metadata for plugin '{pluginId}' during bulk fetch", pluginId);
            }
        }

        // Return plugin metadata collection
        return results;
    }
}