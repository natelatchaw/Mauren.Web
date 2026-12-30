using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Application.Features.Configuration;
using Mauren.Discord.Infrastructure.Plugins;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

/// <summary>
/// Unit tests for <see cref="PluginArchiveManager"/> (<c>CONC-03</c>).
/// </summary>
public sealed class PluginArchiveManagerTests : IDisposable
{
    private readonly String _tempRoot;
    private readonly PluginArchiveManager _archiveManager;

    /// <summary>
    /// Initializes a new instance of <see cref="PluginArchiveManagerTests"/>.
    /// </summary>
    public PluginArchiveManagerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"mauren-archive-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);

        StubOptionsProvider optionsProvider = new(new BotOptions { PluginPath = _tempRoot });
        _archiveManager = new PluginArchiveManager(NullLogger<PluginArchiveManager>.Instance, optionsProvider);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that <see cref="IPluginArchiveManager.DeleteArchiveAsync"/> removes the target plugin directory
    /// and leaves no leftover tombstone directories.
    /// </summary>
    [Fact]
    public async Task DeleteArchiveAsync_RemovesDirectoryCleanlyWithoutLeftoverTombstones()
    {
        String pluginDir = Path.Combine(_tempRoot, "my-plugin");
        Directory.CreateDirectory(pluginDir);
        await File.WriteAllTextAsync(Path.Combine(pluginDir, "plugin.json"), "{}");

        IPluginArchiveManager manager = _archiveManager;
        await manager.DeleteArchiveAsync("my-plugin");

        Assert.False(Directory.Exists(pluginDir));
        Assert.Empty(Directory.GetDirectories(_tempRoot));
    }

    /// <summary>
    /// Verifies that <see cref="IPluginArchiveManager.DeleteArchiveAsync"/> rejects path traversal outside the plugin root.
    /// </summary>
    [Fact]
    public async Task DeleteArchiveAsync_RejectsPathTraversal()
    {
        IPluginArchiveManager manager = _archiveManager;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => manager.DeleteArchiveAsync("../outside"));
    }

    /// <summary>
    /// Verifies that <see cref="IPluginArchiveManager.DeleteArchiveAsync"/> resolves a relative
    /// <see cref="BotOptions.PluginPath"/> against the injected <c>Config</c> <see cref="IFileProvider"/>.
    /// </summary>
    [Fact]
    public async Task DeleteArchiveAsync_ResolvesRelativePluginPathAgainstConfigProvider()
    {
        String configDir = Path.Combine(_tempRoot, "config");
        String pluginDir = Path.Combine(configDir, "Plugins", "relative-plugin");
        Directory.CreateDirectory(pluginDir);
        await File.WriteAllTextAsync(Path.Combine(pluginDir, "plugin.json"), "{}");

        using PhysicalFileProvider configProvider = new(configDir);
        StubOptionsProvider optionsProvider = new(new BotOptions { PluginPath = "Plugins" });
        IPluginArchiveManager manager = new PluginArchiveManager(
            NullLogger<PluginArchiveManager>.Instance,
            optionsProvider,
            configProvider);

        await manager.DeleteArchiveAsync("relative-plugin");

        Assert.False(Directory.Exists(pluginDir));
    }

    /// <summary>
    /// Minimal stub <see cref="IOptionsProvider{TOptions}"/> for unit testing.
    /// </summary>
    private sealed class StubOptionsProvider : IOptionsProvider<BotOptions>
    {
        public StubOptionsProvider(BotOptions current)
        {
            Current = current;
        }

        /// <inheritdoc/>
        public BotOptions Current { get; }

        /// <inheritdoc/>
        public Task UpdateAsync(Action<BotOptions> configureOptions, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc/>
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc/>
        public IDisposable Subscribe(IObserver<BotOptions> observer) => new NoopDisposable();

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose() { }
        }
    }
}
