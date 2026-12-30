using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Configuration;
using Mauren.Discord.Infrastructure.Plugins;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

/// <summary>
/// Unit tests for <see cref="PluginFileProviderFactory"/>.
/// </summary>
public sealed class PluginFileProviderFactoryTests : IDisposable
{
    private readonly String _tempRoot;

    /// <summary>
    /// Initializes a new instance of <see cref="PluginFileProviderFactoryTests"/>.
    /// </summary>
    public PluginFileProviderFactoryTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"mauren-fp-factory-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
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
    /// Verifies that a relative <see cref="BotOptions.PluginPath"/> resolves against the <c>Config</c> provider root.
    /// </summary>
    [Fact]
    public void GetProvider_ResolvesRelativePluginPathAgainstConfigProviderRoot()
    {
        using PhysicalFileProvider configProvider = new(_tempRoot);
        StubOptionsProvider optionsProvider = new(new BotOptions { PluginPath = "Plugins" });
        IPluginFileProviderFactory factory = new PluginFileProviderFactory(configProvider, optionsProvider);

        IFileProvider result = factory.GetProvider();
        PhysicalFileProvider physicalResult = Assert.IsType<PhysicalFileProvider>(result);

        String expectedPath = Path.GetFullPath(Path.Combine(_tempRoot, "Plugins")) + Path.DirectorySeparatorChar;
        Assert.Equal(expectedPath, physicalResult.Root, ignoreCase: true);
        Assert.True(Directory.Exists(physicalResult.Root));
    }

    /// <summary>
    /// Verifies that a rooted <see cref="BotOptions.PluginPath"/> is used directly without anchoring to the <c>Config</c> root.
    /// </summary>
    [Fact]
    public void GetProvider_UsesRootedPluginPathDirectly()
    {
        String configDir = Path.Combine(_tempRoot, "config");
        String customPluginsDir = Path.Combine(_tempRoot, "custom-plugins");
        Directory.CreateDirectory(configDir);

        using PhysicalFileProvider configProvider = new(configDir);
        StubOptionsProvider optionsProvider = new(new BotOptions { PluginPath = customPluginsDir });
        IPluginFileProviderFactory factory = new PluginFileProviderFactory(configProvider, optionsProvider);

        IFileProvider result = factory.GetProvider();
        PhysicalFileProvider physicalResult = Assert.IsType<PhysicalFileProvider>(result);

        String expectedPath = Path.GetFullPath(customPluginsDir) + Path.DirectorySeparatorChar;
        Assert.Equal(expectedPath, physicalResult.Root, ignoreCase: true);
        Assert.True(Directory.Exists(physicalResult.Root));
    }

    private sealed class StubOptionsProvider : IOptionsProvider<BotOptions>
    {
        public StubOptionsProvider(BotOptions current) => Current = current;
        public BotOptions Current { get; }
        public Task UpdateAsync(Action<BotOptions> configureOptions, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public IDisposable Subscribe(IObserver<BotOptions> observer) => new NoopDisposable();

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose() { }
        }
    }
}
