using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Core;
using Microsoft.Extensions.FileProviders;

namespace Mauren.Discord.Application.Abstractions.Plugins;

/// <summary>
/// Parses plugin metadata from <c>plugin.json</c> and resolves plugin-scoped or remote icon URIs.
/// </summary>
public interface IManifestParser
{
    /// <summary>
    /// Reads and deserializes <c>plugin.json</c> from <paramref name="subpath"/>, resolving
    /// <see cref="PluginMetadata.Icon"/>.
    /// </summary>
    /// <param name="fileProvider">The file provider rooted at the plugins directory.</param>
    /// <param name="subpath">The virtual directory subpath of the plugin.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The parsed <see cref="PluginMetadata"/>, or <see langword="null"/> if unavailable or invalid.</returns>
    Task<PluginMetadata?> ParseMetadataAsync(
        IFileProvider fileProvider,
        String subpath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a plugin icon <see cref="Uri"/> (relative path or <c>https://</c> URL) to a
    /// <c>data:</c> or <c>https:</c> <see cref="Uri"/>.
    /// </summary>
    /// <param name="fileProvider">The file provider rooted at the plugins directory.</param>
    /// <param name="subpath">The virtual directory subpath of the plugin.</param>
    /// <param name="iconReference">The raw icon reference from <c>plugin.json</c>, or <see langword="null"/> for default fallback.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A resolved <c>data:</c> or <c>https:</c> <see cref="Uri"/>, or <see langword="null"/> if missing or invalid.</returns>
    Task<Uri?> ResolveIconAsync(
        IFileProvider fileProvider,
        String subpath,
        Uri? iconReference,
        CancellationToken cancellationToken = default);
}
