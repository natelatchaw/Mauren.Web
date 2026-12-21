using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Application.Features.Plugins;
using Mauren.Discord.Core;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

/// <summary>
/// Unit tests for <see cref="UploadPluginCommandHandler"/> (<c>CONC-04</c>).
/// </summary>
public sealed class UploadPluginCommandHandlerTests
{
    private readonly StubPluginRepository _pluginRepository = new();
    private readonly StubPluginArchiveManager _archiveManager = new();
    private readonly ICommandHandler<UploadPluginCommand, Result> _handler;

    /// <summary>
    /// Initializes a new instance of <see cref="UploadPluginCommandHandlerTests"/>.
    /// </summary>
    public UploadPluginCommandHandlerTests()
    {
        _handler = new UploadPluginCommandHandler(_pluginRepository, _archiveManager);
    }

    /// <summary>
    /// Verifies that an invalid/empty archive upload deletes the extracted directory and returns failure.
    /// </summary>
    [Fact]
    public async Task HandleAsync_DeletesExtractedArchiveAndReturnsFailureWhenLoadFails()
    {
        _archiveManager.NextSubpath = "bad-upload";
        _pluginRepository.ThrowOnLoadSubpaths.Add("bad-upload");

        using MemoryStream stream = new();
        Result result = await _handler.HandleAsync(new UploadPluginCommand("plugin.zip", "application/zip", stream));

        Assert.False(result.IsSuccess);
        Assert.Single(_archiveManager.DeletedSubpaths, "bad-upload");
    }

    /// <summary>
    /// Verifies that uploading a conflicting plugin performs an atomic upgrade:
    /// unloads the old subpath, loads the new subpath, and deletes the old subpath.
    /// </summary>
    [Fact]
    public async Task HandleAsync_PerformsAtomicUpgradeWhenConflictingPluginExists()
    {
        _archiveManager.NextSubpath = "new-subpath";
        _pluginRepository.ConflictingSubpathsToReturn.Add("old-subpath");

        using MemoryStream stream = new();
        Result result = await _handler.HandleAsync(new UploadPluginCommand("plugin.zip", "application/zip", stream));

        Assert.True(result.IsSuccess);
        Assert.Single(_pluginRepository.UnloadedSubpaths, "old-subpath");
        Assert.Single(_pluginRepository.LoadedSubpaths, "new-subpath");
        Assert.Single(_archiveManager.DeletedSubpaths, "old-subpath");
    }

    /// <summary>
    /// Verifies that when loading the new archive fails during an upgrade,
    /// the previously unloaded subpath is reloaded and the failed upload directory is deleted.
    /// </summary>
    [Fact]
    public async Task HandleAsync_RollsBackOldPluginAndDeletesNewSubpathWhenUpgradeLoadFails()
    {
        _archiveManager.NextSubpath = "broken-new";
        _pluginRepository.ConflictingSubpathsToReturn.Add("old-subpath");
        _pluginRepository.ThrowOnLoadSubpaths.Add("broken-new");

        using MemoryStream stream = new();
        Result result = await _handler.HandleAsync(new UploadPluginCommand("plugin.zip", "application/zip", stream));

        Assert.False(result.IsSuccess);
        Assert.Single(_pluginRepository.UnloadedSubpaths, "old-subpath");
        Assert.Contains("old-subpath", _pluginRepository.LoadedSubpaths);
        Assert.Single(_archiveManager.DeletedSubpaths, "broken-new");
        Assert.DoesNotContain("old-subpath", _archiveManager.DeletedSubpaths);
    }

    /// <summary>
    /// Stub <see cref="IPluginRepository"/> for testing upload and atomic upgrade flows.
    /// </summary>
    private sealed class StubPluginRepository : IPluginRepository
    {
        public event Action? PluginsChanged { add { } remove { } }
        public List<String> ConflictingSubpathsToReturn { get; } = [];

        public HashSet<String> ThrowOnLoadSubpaths { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<String> LoadedSubpaths { get; } = [];

        public List<String> UnloadedSubpaths { get; } = [];

        /// <inheritdoc/>
        public Task LoadAsync(String subpath, CancellationToken cancellationToken = default)
        {
            if (ThrowOnLoadSubpaths.Contains(subpath))
            {
                throw new InvalidOperationException($"Simulated load failure for '{subpath}'.");
            }

            LoadedSubpaths.Add(subpath);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task UnloadAsync(String subpath, CancellationToken cancellationToken = default)
        {
            UnloadedSubpaths.Add(subpath);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task UnloadAllAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task<PluginManifest> GetMetadata(String pluginId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <inheritdoc/>
        public Task<IEnumerable<PluginManifest>> GetAllMetadata(CancellationToken cancellationToken = default) =>
            Task.FromResult<IEnumerable<PluginManifest>>([]);

        /// <inheritdoc/>
        public Task<IReadOnlyList<String>> FindConflictingSubpathsAsync(String subpath, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<String>>(ConflictingSubpathsToReturn.ToArray());
    }

    /// <summary>
    /// Stub <see cref="IPluginArchiveManager"/> recording extracted and deleted subpaths.
    /// </summary>
    private sealed class StubPluginArchiveManager : IPluginArchiveManager
    {
        public String NextSubpath { get; set; } = "extracted";

        public List<String> DeletedSubpaths { get; } = [];

        /// <inheritdoc/>
        public Task<String> ExtractArchiveAsync(Stream stream, CancellationToken cancellationToken = default) =>
            Task.FromResult(NextSubpath);

        /// <inheritdoc/>
        public Task DeleteArchiveAsync(String subpath, CancellationToken cancellationToken = default)
        {
            DeletedSubpaths.Add(subpath);
            return Task.CompletedTask;
        }
    }
}
