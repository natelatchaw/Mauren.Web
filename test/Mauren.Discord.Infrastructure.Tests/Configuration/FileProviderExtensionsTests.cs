using System;
using System.Collections.Generic;
using System.IO;
using Mauren.Discord.Core;
using Mauren.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Configuration;

/// <summary>
/// Unit tests for <see cref="IFileProviderExtensions.AddFileProviders"/>.
/// </summary>
public sealed class FileProviderExtensionsTests : IDisposable
{
    private readonly String _tempRoot;

    /// <summary>
    /// Initializes a new instance of <see cref="FileProviderExtensionsTests"/>.
    /// </summary>
    public FileProviderExtensionsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"mauren-fp-ext-tests-{Guid.NewGuid():N}");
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
    /// Verifies that <see cref="IFileProviderExtensions.AddFileProviders"/> registers explicit keyed
    /// <see cref="IFileProvider"/> instances for <see cref="FileProviderKeys.Config"/> and
    /// <see cref="FileProviderKeys.Media"/> with no default unkeyed <see cref="IFileProvider"/>.
    /// </summary>
    [Fact]
    public void AddFileProviders_RegistersExplicitKeyedProvidersOnly()
    {
        String configDir = Path.Combine(_tempRoot, "custom-config");
        String mediaDir = Path.Combine(_tempRoot, "custom-media");

        ConfigurationManager configuration = new();
        configuration.AddInMemoryCollection(new Dictionary<String, String?>
        {
            ["Storage:ConfigPath"] = configDir,
            ["Storage:MediaPath"] = mediaDir,
        });

        ServiceCollection services = new();
        services.AddFileProviders(configuration, new StubHostEnvironment(_tempRoot));

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Null(provider.GetService<IFileProvider>());

        IFileProvider configProvider = provider.GetRequiredKeyedService<IFileProvider>(FileProviderKeys.Config);
        IFileProvider mediaProvider = provider.GetRequiredKeyedService<IFileProvider>(FileProviderKeys.Media);

        PhysicalFileProvider physicalConfig = Assert.IsType<PhysicalFileProvider>(configProvider);
        PhysicalFileProvider physicalMedia = Assert.IsType<PhysicalFileProvider>(mediaProvider);

        Assert.Equal(Path.GetFullPath(configDir) + Path.DirectorySeparatorChar, physicalConfig.Root, ignoreCase: true);
        Assert.Equal(Path.GetFullPath(mediaDir) + Path.DirectorySeparatorChar, physicalMedia.Root, ignoreCase: true);
        Assert.True(Directory.Exists(configDir));
        Assert.True(Directory.Exists(mediaDir));
    }

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public StubHostEnvironment(String contentRootPath) => ContentRootPath = contentRootPath;
        public String EnvironmentName { get; set; } = Environments.Development;
        public String ApplicationName { get; set; } = "Mauren.Web.Tests";
        public String ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
