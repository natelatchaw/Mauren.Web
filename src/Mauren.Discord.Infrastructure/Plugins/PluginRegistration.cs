using System;
using System.Collections.Generic;
using Mauren.Discord.Core;
using Microsoft.Extensions.FileProviders;

namespace Mauren.Discord.Infrastructure.Plugins;

/// <summary>
/// Represents a loaded plugin assembly registration and its directory subpath.
/// </summary>
internal class PluginRegistration
{
    /// <summary>
    /// Gets or sets the unique plugin context identifier.
    /// </summary>
    public required String Id { get; init; }

    /// <summary>
    /// Gets or sets the relative plugin directory subpath.
    /// </summary>
    public required String Subpath { get; init; }

    /// <summary>
    /// Gets or sets the file metadata for the loaded plugin assembly.
    /// </summary>
    public required IFileInfo FileInfo { get; init; }

    /// <summary>
    /// Gets or sets the simple assembly name of the plugin's entry assembly.
    /// </summary>
    public required String EntryAssemblyName { get; init; }

    /// <summary>
    /// Gets the authorization requirements discovered on the plugin's Razor <c>@page</c> components.
    /// </summary>
    public IReadOnlyList<PluginPageAuthorization> PageAuthorizations { get; init; } = [];
}

