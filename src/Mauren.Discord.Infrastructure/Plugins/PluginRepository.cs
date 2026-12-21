using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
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
internal class PluginRepository<TContract> : IPluginRepository<TContract>, IDisposable
{
    /// <summary>
    /// Filename of the plugin manifest used to determine package completeness during startup scanning.
    /// </summary>
    private const String ManifestFilename = JsonManifestParser.ManifestFilename;

    /// <summary>
    /// Logger instance for plugin lifecycle diagnostics.
    /// </summary>
    private readonly ILogger<PluginRepository<TContract>> _logger;

    /// <summary>
    /// Factory providing the file provider rooted at the plugin directory.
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
    /// Thread-safe registry mapping loaded plugin IDs to their registrations.
    /// </summary>
    private readonly ConcurrentDictionary<String, PluginRegistration> _registry;

    /// <summary>
    /// Serializes plugin repository lifecycle operations.
    /// </summary>
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    /// <summary>
    /// Completes once the initial <see cref="IPluginRepository.InitializeAsync"/> scan has finished.
    /// </summary>
    private readonly TaskCompletionSource _initializedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Tracks whether <see cref="IPluginRepository.InitializeAsync"/> has been started.
    /// </summary>
    private volatile Boolean _initializationStarted;

    /// <inheritdoc/>
    public event Action? PluginsChanged;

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

        _registry = new ConcurrentDictionary<String, PluginRegistration>(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    async Task IPluginRepository.InitializeAsync(CancellationToken cancellationToken)
    {
        _initializationStarted = true;
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await InitializeCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _initializedTcs.TrySetResult();
            _syncLock.Release();
        }

        PluginsChanged?.Invoke();
    }

    /// <inheritdoc/>
    async Task IPluginRepository.LoadAsync(String subpath, CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadCoreAsync(subpath, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }

        PluginsChanged?.Invoke();
    }

    /// <inheritdoc/>
    async Task IPluginRepository.UnloadAsync(String subpath, CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await UnloadCoreAsync(subpath, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }

        PluginsChanged?.Invoke();
    }

    /// <inheritdoc/>
    async Task IPluginRepository.UnloadAllAsync(CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await UnloadAllCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }

        PluginsChanged?.Invoke();
    }

    /// <inheritdoc/>
    async Task<PluginManifest> IPluginRepository.GetMetadata(String pluginId, CancellationToken cancellationToken)
    {
        // Try to get the plugin registration by its identifier
        if (!_registry.TryGetValue(pluginId, out PluginRegistration? registration))
        {
            throw new InvalidOperationException($"Lookup failed for plugin '{pluginId}'");
        }

        // If the registration subpath is null or whitespace
        if (String.IsNullOrWhiteSpace(registration.Subpath))
        {
            throw new InvalidOperationException($"Invalid subpath provided for plugin '{pluginId}'");
        }

        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Parse the manifest's metadata
        PluginMetadata? metadata = await _manifestParser
            .ParseMetadataAsync(fileProvider, registration.Subpath, cancellationToken)
            .ConfigureAwait(false);

        return new PluginManifest
        {
            Id = registration.Id,
            Subpath = registration.Subpath,
            Metadata = metadata,
            PageAuthorizations = registration.PageAuthorizations,
        };
    }

    /// <inheritdoc/>
    async Task<IEnumerable<PluginManifest>> IPluginRepository.GetAllMetadata(CancellationToken cancellationToken)
    {
        if (_initializationStarted)
        {
            await _initializedTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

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

    /// <inheritdoc/>
    Task<IReadOnlyList<String>> IPluginRepository.FindConflictingSubpathsAsync(String subpath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IFileProvider fileProvider = _fileProviderFactory.GetProvider();
        IDirectoryContents directoryContents = fileProvider.GetDirectoryContents(subpath);

        // .deps.json filenames identify entry-point assemblies without loading any DLLs
        HashSet<String> candidateAssemblyNames = directoryContents
            .Where(fileInfo => !fileInfo.IsDirectory)
            .Where(fileInfo => fileInfo.Name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase))
            .Select(fileInfo => fileInfo.Name[..^".deps.json".Length])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (candidateAssemblyNames.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<String>>([]);
        }

        IReadOnlyList<String> conflictingSubpaths = _registry.Values
            .Where(registration => !String.Equals(registration.Subpath, subpath, StringComparison.OrdinalIgnoreCase))
            .Where(registration => candidateAssemblyNames.Contains(registration.EntryAssemblyName))
            .Select(registration => registration.Subpath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(conflictingSubpaths);
    }

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _syncLock.Dispose();
    }

    /// <summary>
    /// Scans the root plugins directory and all subdirectories for plugins without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous initialization operation.</returns>
    private async Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Sweep tombstone directories
        await SweepTombstoneDirectoriesAsync(fileProvider).ConfigureAwait(false);

        // Enumerate the root directory
        IDirectoryContents contents = fileProvider.GetDirectoryContents(String.Empty);

        try
        {
            // Load any plugins sitting directly in the root folder (subpath = "")
            await LoadCoreAsync(String.Empty, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.Log(LogLevel.Debug, exception, "No root-level plugins loaded during initialization");
            }
        }

        // Order non-tombstone subdirectories so complete (plugin.json present) and newest folders load first
        List<IFileInfo> directories = contents
            // Filter to non-tombstone directories only
            .Where(fileInfo => fileInfo.IsDirectory &&
                               !fileInfo.Name.StartsWith(PluginArchiveManager.TombstonePrefix, StringComparison.OrdinalIgnoreCase))
            // Order so directories with plugin.json come first
            .OrderByDescending(directory => fileProvider.GetFileInfo($"{directory.Name}/{ManifestFilename}").Exists)
            // Order by directory modification timestamp descending
            .ThenByDescending(directory => directory.LastModified)
            .ToList();

        // Iterate over the collection of subdirectories
        foreach (IFileInfo directory in directories)
        {
            try
            {
                // Load the plugins found inside the subdirectory using its folder name as the subpath
                await LoadCoreAsync(directory.Name, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.Log(LogLevel.Debug, exception, "Failed to initialize plugins in subdirectory '{directory}'", directory.Name);
            }
        }
    }

    /// <summary>
    /// Scans and registers plugins at <paramref name="subpath"/> without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="subpath">The relative plugin directory subpath.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous load operation.</returns>
    private async Task LoadCoreAsync(String subpath, CancellationToken cancellationToken)
    {
        // Get the current file provider from the factory
        IFileProvider fileProvider = _fileProviderFactory.GetProvider();

        // Snapshot existing plugin identifiers
        HashSet<String> existingPluginIds = _pluginLoader.Plugins
            .Select(pluginContext => pluginContext.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Scan the file provider at the subpath for plugins
        await _pluginLoader.ScanAsync(fileProvider, subpath, cancellationToken).ConfigureAwait(false);

        // Determine loaded plugin contexts
        List<IPluginContext<TContract>> loadedPluginContexts = _pluginLoader.Plugins
            // Filter existing plugin IDs from all loaded plugin contexts 
            .Where(pluginContext => !existingPluginIds.Contains(pluginContext.Id))
            // Snapshot with a list
            .ToList();

        if (loadedPluginContexts.Count == 0)
        {
            throw new InvalidOperationException($"No valid plugins were found in '{subpath}'");
        }

        Int32 registeredPluginContextCount = 0;
        String? duplicateMessage = null;

        // Iterate over loaded plugin contexts
        foreach (IPluginContext<TContract> pluginContext in loadedPluginContexts)
        {
            String entryAssemblyName = GetEntryAssemblyName(pluginContext);

            PluginRegistration? existing = _registry.Values.FirstOrDefault(registration =>
                !String.Equals(registration.Id, pluginContext.Id, StringComparison.OrdinalIgnoreCase) &&
                String.Equals(registration.EntryAssemblyName, entryAssemblyName, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.Log(LogLevel.Warning,
                        "Skipping duplicate plugin assembly '{AssemblyName}' in '{Subpath}': already loaded from '{ExistingSubpath}'",
                        entryAssemblyName, subpath, existing.Subpath);
                }

                await _pluginLoader.UnloadAsync(pluginContext.Id, CancellationToken.None).ConfigureAwait(false);
                duplicateMessage ??= $"Plugin assembly '{entryAssemblyName}' is already loaded from '{existing.Subpath}'";
                continue;
            }

            // Initialize a plugin registration from the loaded plugin context
            PluginRegistration pluginRegistration = new()
            {
                Id = pluginContext.Id,
                Subpath = subpath,
                FileInfo = pluginContext.SourceFile,
                EntryAssemblyName = entryAssemblyName,
                PageAuthorizations = PluginPageAuthorizationScanner.Scan(pluginContext.EntryAssembly),
            };

            _registry[pluginContext.Id] = pluginRegistration;
            registeredPluginContextCount++;
        }

        if (registeredPluginContextCount == 0 && duplicateMessage is not null)
        {
            throw new InvalidOperationException(duplicateMessage);
        }
    }

    /// <summary>
    /// Unloads all plugins registered under <paramref name="subpath"/> without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="subpath">The relative plugin directory subpath.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous unload operation.</returns>
    private async Task UnloadCoreAsync(String subpath, CancellationToken cancellationToken)
    {
        // Enumerate all registered files that match the provided subpath
        List<String> pluginIds = _registry
            // Filter to entries where the plugin registration's subpath matches the provided subpath
            .Where(entry => entry.Value.Subpath.Equals(subpath, StringComparison.OrdinalIgnoreCase))
            // Map each entry to its key
            .Select(entry => entry.Key)
            .ToList();

        // Iterate over enumerated plugin IDs
        foreach (String pluginId in pluginIds)
        {
            try
            {
                // Remove the entry from the registry using its exact key
                if (!_registry.TryRemove(pluginId, out PluginRegistration? _))
                {
                    continue;
                }

                // Unload the plugin context by its identifier
                await _pluginLoader.UnloadAsync(pluginId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.Log(LogLevel.Debug, exception, "Unload failed for plugin '{PluginId}'", pluginId);
                }
            }
        }
    }

    /// <summary>
    /// Unloads all registered plugins without acquiring <see cref="_syncLock"/>.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous unload operation.</returns>
    private async Task UnloadAllCoreAsync(CancellationToken cancellationToken)
    {
        // Iterate over the collection of registered files
        foreach (String pluginId in _registry.Keys.ToList())
        {
            try
            {
                // Try to remove the plugin registration by its ID
                if (!_registry.TryRemove(pluginId, out PluginRegistration? _))
                {
                    continue;
                }

                // Unload the plugin context by its identifier
                await _pluginLoader.UnloadAsync(pluginId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.Log(LogLevel.Debug, exception, "Unload failed for plugin '{PluginId}'", pluginId);
                }
            }
        }
    }

    /// <summary>
    /// Deletes any leftover quarantined tombstone directories from previous runs.
    /// </summary>
    /// <param name="fileProvider">The file provider rooted at the plugins directory.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous sweep operation.</returns>
    private Task SweepTombstoneDirectoriesAsync(IFileProvider fileProvider)
    {
        try
        {
            IEnumerable<String> tombstonePaths = fileProvider switch
            {
                PhysicalFileProvider physicalFileProvider => Directory.EnumerateDirectories(physicalFileProvider.Root,
                    $"{PluginArchiveManager.TombstonePrefix}*", SearchOption.TopDirectoryOnly),
                not null => fileProvider.GetDirectoryContents(String.Empty)
                    .Where(directoryItem => directoryItem.IsDirectory)
                    .Where(directoryItem => directoryItem.Name.StartsWith(PluginArchiveManager.TombstonePrefix,
                        StringComparison.OrdinalIgnoreCase))
                    .Where(directoryItem => !String.IsNullOrWhiteSpace(directoryItem.PhysicalPath))
                    .Select(directoryItem => directoryItem.PhysicalPath!),
                null => [],
            };

            foreach (String tombstonePath in tombstonePaths)
            {
                if (!Directory.Exists(tombstonePath))
                {
                    continue;
                }

                try
                {
                    Directory.Delete(tombstonePath, recursive: true);
                }
                catch (Exception exception)
                {
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.Log(LogLevel.Warning, exception,
                            "Failed to sweep tombstone plugin directory '{Directory}' during startup.",
                            Path.GetFileName(tombstonePath));
                    }
                }
            }

            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    /// <summary>
    /// Resolves the simple entry assembly name for the specified plugin context.
    /// </summary>
    /// <param name="pluginContext">The loaded plugin context.</param>
    /// <returns>The simple assembly name, or the source filename without extension as a fallback.</returns>
    private static String GetEntryAssemblyName(IPluginContext<TContract> pluginContext)
    {
        return pluginContext.EntryAssembly.GetName().Name
            ?? Path.GetFileNameWithoutExtension(pluginContext.SourceFile.Name);
    }
}