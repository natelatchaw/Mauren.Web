using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Discord.Interactions;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Plugins;
using Mauren.Extensions.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

/// <summary>
/// Unit tests for <see cref="PluginRepository{TContract}"/> (<c>BUG-02</c>).
/// </summary>
public sealed class PluginRepositoryTests : IDisposable
{
    private readonly StubFileProviderFactory _fileProviderFactory;
    private readonly StubPluginLoader _pluginLoader;
    private readonly StubManifestParser _manifestParser;
    private readonly PluginRepository<IInteractionModuleBase> _repository;
    private readonly IServiceProvider _emptyProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="PluginRepositoryTests"/>.
    /// </summary>
    public PluginRepositoryTests()
    {
        _fileProviderFactory = new StubFileProviderFactory(new StubFileProvider("plugin-a"));
        _pluginLoader = new StubPluginLoader();
        _manifestParser = new StubManifestParser();
        _repository = new PluginRepository<IInteractionModuleBase>(
            NullLogger<PluginRepository<IInteractionModuleBase>>.Instance,
            _fileProviderFactory,
            _pluginLoader,
            _manifestParser);
        _emptyProvider = new ServiceCollection().BuildServiceProvider();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        (_emptyProvider as IDisposable)?.Dispose();
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.LoadAsync"/> delegates to <see cref="IPluginLoader{TContract}.ScanAsync(IFileProvider, String, CancellationToken)"/>
    /// and keys registrations by normalized <see cref="String"/> plugin ID.
    /// </summary>
    [Fact]
    public async Task LoadAsync_CallsScanAsyncAndRegistersByPluginId()
    {
        _pluginLoader.NextScanContexts["plugin-a"] = new StubPluginContext("plugin-a", _emptyProvider);
        IPluginRepository repo = _repository;

        await repo.LoadAsync("plugin-a");

        Assert.Single(_pluginLoader.ScannedSubpaths, "plugin-a");
        Assert.Empty(_pluginLoader.LoadedFiles);

        PluginManifest manifest = await repo.GetMetadata("PLUGIN-A");
        Assert.Equal("plugin-a", manifest.Id);
        Assert.Equal("plugin-a", manifest.Subpath);
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.LoadAsync"/> throws <see cref="InvalidOperationException"/>
    /// when <see cref="IPluginLoader{TContract}.ScanAsync(IFileProvider, String, CancellationToken)"/> loads zero plugins.
    /// </summary>
    [Fact]
    public async Task LoadAsync_ThrowsWhenZeroPluginsLoaded()
    {
        IPluginRepository repo = _repository;

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repo.LoadAsync("empty-plugin"));

        Assert.Contains("empty-plugin", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.InitializeAsync"/> succeeds when the root directory has no plugins
    /// and loads plugins discovered in subdirectories.
    /// </summary>
    [Fact]
    public async Task InitializeAsync_SucceedsWhenRootHasNoPluginsAndLoadsSubdirectories()
    {
        _pluginLoader.NextScanContexts["plugin-a"] = new StubPluginContext("plugin-a", _emptyProvider);
        IPluginRepository repo = _repository;

        await repo.InitializeAsync();

        PluginManifest manifest = await repo.GetMetadata("plugin-a");
        Assert.Equal("plugin-a", manifest.Subpath);
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.UnloadAsync"/> removes matching registrations and unloads from the loader.
    /// </summary>
    [Fact]
    public async Task UnloadAsync_RemovesMatchingSubpathAndUnloadsFromLoader()
    {
        _pluginLoader.NextScanContexts["plugin-a"] = new StubPluginContext("plugin-a", _emptyProvider);
        IPluginRepository repo = _repository;
        await repo.LoadAsync("plugin-a");

        await repo.UnloadAsync("plugin-a");

        Assert.Single(_pluginLoader.UnloadedPluginIds, "plugin-a");
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.GetMetadata("plugin-a"));
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.LoadAsync"/> rejects and unloads a second subpath
    /// whose entry assembly name is already registered.
    /// </summary>
    [Fact]
    public async Task LoadAsync_RejectsAndUnloadsDuplicateEntryAssemblyName()
    {
        Assembly sharedAssembly = typeof(PluginRepositoryTests).Assembly;
        _pluginLoader.NextScanContexts["plugin-a"] = new StubPluginContext("id-a", _emptyProvider, sharedAssembly);
        _pluginLoader.NextScanContexts["plugin-b"] = new StubPluginContext("id-b", _emptyProvider, sharedAssembly);

        IPluginRepository repo = _repository;
        await repo.LoadAsync("plugin-a");

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repo.LoadAsync("plugin-b"));

        Assert.Contains("plugin-a", exception.Message, StringComparison.Ordinal);
        Assert.Contains("id-b", _pluginLoader.UnloadedPluginIds);
        PluginManifest remaining = Assert.Single(await repo.GetAllMetadata());
        Assert.Equal("id-a", remaining.Id);
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.InitializeAsync"/> prefers the complete (<c>plugin.json</c> present)
    /// and newest folder when duplicate entry assembly names exist across subdirectories.
    /// </summary>
    [Fact]
    public async Task InitializeAsync_PrefersCompleteNewestFolderAndSkipsDuplicate()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        StubFileProvider provider = new(
            new StubDirectoryInfo("old-incomplete", now.AddHours(-2)),
            new StubDirectoryInfo("canonical-complete", now.AddHours(-1)));
        provider.ExistingFiles.Add("canonical-complete/plugin.json");

        PluginRepository<IInteractionModuleBase> repo = new(
            NullLogger<PluginRepository<IInteractionModuleBase>>.Instance,
            new StubFileProviderFactory(provider),
            _pluginLoader,
            _manifestParser);

        Assembly sharedAssembly = typeof(PluginRepositoryTests).Assembly;
        _pluginLoader.NextScanContexts["old-incomplete"] = new StubPluginContext("id-old", _emptyProvider, sharedAssembly);
        _pluginLoader.NextScanContexts["canonical-complete"] = new StubPluginContext("id-canonical", _emptyProvider, sharedAssembly);

        await ((IPluginRepository)repo).InitializeAsync();

        PluginManifest active = Assert.Single(await ((IPluginRepository)repo).GetAllMetadata());
        Assert.Equal("id-canonical", active.Id);
        Assert.Equal("canonical-complete", active.Subpath);
        Assert.Contains("id-old", _pluginLoader.UnloadedPluginIds);
        ((IDisposable)repo).Dispose();
    }

    /// <summary>
    /// Verifies that concurrent <see cref="IPluginRepository.LoadAsync"/> and <see cref="IPluginRepository.UnloadAsync"/>
    /// calls serialize cleanly without corrupting the registry.
    /// </summary>
    [Fact]
    public async Task LoadAndUnloadAsync_SerializesConcurrentOperations()
    {
        StubFileProvider provider = new("plugin-a", "plugin-b");
        PluginRepository<IInteractionModuleBase> repo = new(
            NullLogger<PluginRepository<IInteractionModuleBase>>.Instance,
            new StubFileProviderFactory(provider),
            _pluginLoader,
            _manifestParser);

        _pluginLoader.NextScanContexts["plugin-a"] = new StubPluginContext("id-a", _emptyProvider, typeof(PluginRepositoryTests).Assembly);
        _pluginLoader.NextScanContexts["plugin-b"] = new StubPluginContext("id-b", _emptyProvider, typeof(IPluginRepository).Assembly);

        IPluginRepository repository = repo;
        await Task.WhenAll(
            repository.LoadAsync("plugin-a"),
            repository.LoadAsync("plugin-b"));

        Assert.Equal(2, (await repository.GetAllMetadata()).Count());

        await Task.WhenAll(
            repository.UnloadAsync("plugin-a"),
            repository.UnloadAsync("plugin-b"));

        Assert.Empty(await repository.GetAllMetadata());
        ((IDisposable)repo).Dispose();
    }

    /// <summary>
    /// Verifies that <see cref="IPluginRepository.InitializeAsync"/> ignores and sweeps leftover tombstone directories.
    /// </summary>
    [Fact]
    public async Task InitializeAsync_IgnoresAndSweepsTombstoneDirectories()
    {
        String tempRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"mauren-repo-tests-{Guid.NewGuid():N}");
        System.IO.Directory.CreateDirectory(tempRoot);

        try
        {
            String tombstoneDir = System.IO.Path.Combine(tempRoot, $"{PluginArchiveManager.TombstonePrefix}stale-123");
            String activeDir = System.IO.Path.Combine(tempRoot, "active-plugin");
            System.IO.Directory.CreateDirectory(tombstoneDir);
            System.IO.Directory.CreateDirectory(activeDir);

            using PhysicalFileProvider physicalProvider = new(tempRoot);
            PluginRepository<IInteractionModuleBase> repo = new(
                NullLogger<PluginRepository<IInteractionModuleBase>>.Instance,
                new StubFileProviderFactory(physicalProvider),
                _pluginLoader,
                _manifestParser);

            _pluginLoader.NextScanContexts["active-plugin"] = new StubPluginContext("id-active", _emptyProvider);

            await ((IPluginRepository)repo).InitializeAsync();

            Assert.False(System.IO.Directory.Exists(tombstoneDir));
            Assert.DoesNotContain($"{PluginArchiveManager.TombstonePrefix}stale-123", _pluginLoader.ScannedSubpaths);
            Assert.Contains("active-plugin", _pluginLoader.ScannedSubpaths);
            ((IDisposable)repo).Dispose();
        }
        finally
        {
            if (System.IO.Directory.Exists(tempRoot))
            {
                System.IO.Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    /// <summary>
    /// Minimal stub <see cref="IPluginFileProviderFactory"/> for unit testing.
    /// </summary>
    private sealed class StubFileProviderFactory : IPluginFileProviderFactory
    {
        private readonly IFileProvider _fileProvider;

        public StubFileProviderFactory(IFileProvider fileProvider)
        {
            _fileProvider = fileProvider;
        }

        /// <inheritdoc/>
        public IFileProvider GetProvider() => _fileProvider;
    }

    /// <summary>
    /// Minimal stub <see cref="IFileProvider"/> exposing root subdirectories.
    /// </summary>
    private sealed class StubFileProvider : IFileProvider
    {
        private readonly StubDirectoryInfo[] _subdirectories;

        public HashSet<String> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

        public StubFileProvider(params String[] subdirectories)
        {
            _subdirectories = subdirectories
                .Select(name => new StubDirectoryInfo(name))
                .ToArray();
        }

        public StubFileProvider(params StubDirectoryInfo[] subdirectories)
        {
            _subdirectories = subdirectories;
        }

        /// <inheritdoc/>
        public IDirectoryContents GetDirectoryContents(String subpath)
        {
            if (String.IsNullOrEmpty(subpath))
            {
                return new StubDirectoryContents(_subdirectories);
            }

            return new StubDirectoryContents([]);
        }

        /// <inheritdoc/>
        public IFileInfo GetFileInfo(String subpath) =>
            ExistingFiles.Contains(subpath)
                ? new StubFileInfo(subpath)
                : new NotFoundFileInfo(subpath);

        /// <inheritdoc/>
        public IChangeToken Watch(String filter) => NullChangeToken.Singleton;
    }

    /// <summary>
    /// Minimal stub file <see cref="IFileInfo"/> for existing virtual files.
    /// </summary>
    private sealed class StubFileInfo : IFileInfo
    {
        public StubFileInfo(String name)
        {
            Name = name;
        }

        /// <inheritdoc/>
        public Boolean Exists => true;

        /// <inheritdoc/>
        public Int64 Length => 0;

        /// <inheritdoc/>
        public String? PhysicalPath => null;

        /// <inheritdoc/>
        public String Name { get; }

        /// <inheritdoc/>
        public DateTimeOffset LastModified => DateTimeOffset.UtcNow;

        /// <inheritdoc/>
        public Boolean IsDirectory => false;

        /// <inheritdoc/>
        public System.IO.Stream CreateReadStream() => System.IO.Stream.Null;
    }

    /// <summary>
    /// Minimal stub <see cref="IDirectoryContents"/>.
    /// </summary>
    private sealed class StubDirectoryContents : IDirectoryContents
    {
        private readonly IReadOnlyList<IFileInfo> _entries;

        public StubDirectoryContents(IReadOnlyList<IFileInfo> entries)
        {
            _entries = entries;
        }

        /// <inheritdoc/>
        public Boolean Exists => true;

        /// <inheritdoc/>
        public IEnumerator<IFileInfo> GetEnumerator() => _entries.GetEnumerator();

        /// <inheritdoc/>
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// Minimal stub directory <see cref="IFileInfo"/>.
    /// </summary>
    private sealed class StubDirectoryInfo : IFileInfo
    {
        public StubDirectoryInfo(String name, DateTimeOffset? lastModified = null)
        {
            Name = name;
            LastModified = lastModified ?? DateTimeOffset.UtcNow;
        }

        /// <inheritdoc/>
        public Boolean Exists => true;

        /// <inheritdoc/>
        public Int64 Length => -1;

        /// <inheritdoc/>
        public String? PhysicalPath => null;

        /// <inheritdoc/>
        public String Name { get; }

        /// <inheritdoc/>
        public DateTimeOffset LastModified { get; }

        /// <inheritdoc/>
        public Boolean IsDirectory => true;

        /// <inheritdoc/>
        public System.IO.Stream CreateReadStream() => throw new NotSupportedException();
    }

    /// <summary>
    /// Minimal stub <see cref="IManifestParser"/> for unit testing.
    /// </summary>
    private sealed class StubManifestParser : IManifestParser
    {
        /// <inheritdoc/>
        public Task<PluginMetadata?> ParseMetadataAsync(
            IFileProvider fileProvider,
            String subpath,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<PluginMetadata?>(null);
        }

        /// <inheritdoc/>
        public Task<Uri?> ResolveIconAsync(
            IFileProvider fileProvider,
            String subpath,
            Uri? iconReference,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Uri?>(null);
        }
    }

    /// <summary>
    /// Stub <see cref="IPluginLoader{TContract}"/> recording scan/load/unload calls.
    /// </summary>
    private sealed class StubPluginLoader : IPluginLoader<IInteractionModuleBase>
    {
        private readonly List<IPluginContext<IInteractionModuleBase>> _plugins = [];

        public Dictionary<String, IPluginContext<IInteractionModuleBase>> NextScanContexts { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        public List<String> ScannedSubpaths { get; } = [];

        public List<IFileInfo> LoadedFiles { get; } = [];

        public List<String> UnloadedPluginIds { get; } = [];

        /// <inheritdoc/>
        public IReadOnlyCollection<IPluginContext<IInteractionModuleBase>> Plugins => _plugins;

        /// <inheritdoc/>
        public IDisposable Subscribe(IPluginLifecycleHandler<IInteractionModuleBase> handler) => new NoopDisposable();

        /// <inheritdoc/>
        public Boolean TryGetPlugin(String id, [MaybeNullWhen(false)] out IPluginContext<IInteractionModuleBase> plugin)
        {
            plugin = _plugins.FirstOrDefault(context => String.Equals(context.Id, id, StringComparison.OrdinalIgnoreCase));
            return plugin is not null;
        }

        /// <inheritdoc/>
        public Task ScanAsync(IFileProvider fileProvider, CancellationToken cancellationToken = default) =>
            ScanAsync(fileProvider, String.Empty, cancellationToken);

        /// <inheritdoc/>
        public Task ScanAsync(IFileProvider fileProvider, String subpath, CancellationToken cancellationToken = default)
        {
            ScannedSubpaths.Add(subpath);
            if (NextScanContexts.TryGetValue(subpath, out IPluginContext<IInteractionModuleBase>? context))
            {
                _plugins.Add(context);
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task<String> LoadAsync(IFileInfo file, CancellationToken cancellationToken = default)
        {
            LoadedFiles.Add(file);
            return Task.FromResult(file.Name);
        }

        /// <inheritdoc/>
        public Task UnloadAsync(String id, CancellationToken cancellationToken = default)
        {
            UnloadedPluginIds.Add(id);
            _plugins.RemoveAll(context => String.Equals(context.Id, id, StringComparison.OrdinalIgnoreCase));
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task UnloadAllAsync(CancellationToken cancellationToken = default)
        {
            _plugins.Clear();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Minimal stub <see cref="IPluginContext{TContract}"/> for unit testing.
    /// </summary>
    private sealed class StubPluginContext : IPluginContext<IInteractionModuleBase>
    {
        public StubPluginContext(String id, IServiceProvider provider, Assembly? entryAssembly = null)
        {
            Id = id;
            Provider = provider;
            Types = [];
            EntryAssembly = entryAssembly ?? typeof(StubPluginContext).Assembly;
            Context = AssemblyLoadContext.Default;
            SourceFile = new NotFoundFileInfo(id);
            LoadedAt = DateTimeOffset.UtcNow;
        }

        /// <inheritdoc/>
        public String Id { get; }

        /// <inheritdoc/>
        public IEnumerable<Type> Types { get; }

        /// <inheritdoc/>
        public AssemblyLoadContext Context { get; }

        /// <inheritdoc/>
        public IServiceProvider Provider { get; }

        /// <inheritdoc/>
        public Assembly EntryAssembly { get; }

        /// <inheritdoc/>
        public IFileInfo SourceFile { get; }

        /// <inheritdoc/>
        public DateTimeOffset LoadedAt { get; }
    }

    /// <summary>
    /// No-op <see cref="IDisposable"/>.
    /// </summary>
    private sealed class NoopDisposable : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() { }
    }
}
