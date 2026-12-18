using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Application.Features.Plugins;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Plugins;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

/// <summary>
/// Unit tests for <see cref="JsonManifestParser"/> and <see cref="PluginTileExtensions"/>.
/// </summary>
public sealed class JsonManifestParserTests : IDisposable
{
    private readonly String _tempRoot;

    /// <summary>
    /// Initializes a new instance of <see cref="JsonManifestParserTests"/>.
    /// </summary>
    public JsonManifestParserTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"mauren-manifest-tests-{Guid.NewGuid():N}");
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
    /// Verifies that <see cref="IManifestParser.ParseMetadataAsync"/> parses both <c>Entrypoint</c> and <c>Pages</c>.
    /// </summary>
    [Fact]
    public async Task ParseMetadataAsync_ParsesEntrypointAndPages()
    {
        String pluginDir = Path.Combine(_tempRoot, "sample-plugin");
        Directory.CreateDirectory(pluginDir);
        await File.WriteAllTextAsync(
            Path.Combine(pluginDir, JsonManifestParser.ManifestFilename),
            """
            {
              "Name": "Sample Plugin",
              "Version": "1.0.0",
              "Entrypoint": "/plugins/sample/dashboard",
              "Pages": [
                {
                  "Title": "Dashboard",
                  "Path": "/plugins/sample/dashboard",
                  "Icon": "speedometer2"
                }
              ]
            }
            """);

        using PhysicalFileProvider fileProvider = new(_tempRoot);
        IManifestParser parser = new JsonManifestParser(NullLogger<JsonManifestParser>.Instance);

        PluginMetadata? metadata = await parser.ParseMetadataAsync(fileProvider, "sample-plugin", CancellationToken.None);

        Assert.NotNull(metadata);
        Assert.Equal("Sample Plugin", metadata.Name);
        Assert.Equal("/plugins/sample/dashboard", metadata.Entrypoint);
        Assert.Single(metadata.Pages);
        Assert.Equal("/plugins/sample/dashboard", metadata.Pages[0].Path);
    }

    /// <summary>
    /// Verifies that <see cref="PluginTileExtensions.AsViewModel"/> trims valid local <c>Entrypoint</c> paths and preserves <c>Pages</c>.
    /// </summary>
    [Fact]
    public async Task AsViewModel_ProjectsValidEntrypointAndPages()
    {
        PluginManifest manifest = new()
        {
            Id = "sample-plugin",
            Subpath = "sample-plugin",
            Metadata = new PluginMetadata
            {
                Name = "Sample Plugin",
                Entrypoint = "  /plugins/sample/dashboard  ",
                Pages =
                [
                    new PluginPageMetadata
                    {
                        Title = "Settings",
                        Path = "/plugins/sample/settings",
                    }
                ]
            }
        };

        PluginManifestViewModel viewModel = await manifest.AsViewModel();

        Assert.Equal("/plugins/sample/dashboard", viewModel.Entrypoint);
        Assert.Single(viewModel.Pages);
        Assert.Equal("Settings", viewModel.Pages[0].Title);
    }

    /// <summary>
    /// Verifies that <see cref="PluginTileExtensions.AsViewModel"/> rejects unsafe or non-local <c>Entrypoint</c> values.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plugins/sample/dashboard")]
    [InlineData("//evil.example.com/phish")]
    [InlineData("https://evil.example.com/phish")]
    public async Task AsViewModel_RejectsUnsafeEntrypoint(String? entrypoint)
    {
        PluginManifest manifest = new()
        {
            Id = "sample-plugin",
            Subpath = "sample-plugin",
            Metadata = new PluginMetadata
            {
                Name = "Sample Plugin",
                Entrypoint = entrypoint,
            }
        };

        PluginManifestViewModel viewModel = await manifest.AsViewModel();

        Assert.Null(viewModel.Entrypoint);
    }
}
