using System;

namespace Mauren.Discord.Core;

/// <summary>
/// Dependency injection keys for host <see cref="Microsoft.Extensions.FileProviders.IFileProvider"/> registrations.
/// </summary>
public static class FileProviderKeys
{
    /// <summary>
    /// Key for the persistent configuration and application state file provider (<c>config</c>).
    /// </summary>
    public const String Config = "config";

    /// <summary>
    /// Key for the persistent bulk media storage file provider (<c>media</c>).
    /// </summary>
    public const String Media = "media";
}
