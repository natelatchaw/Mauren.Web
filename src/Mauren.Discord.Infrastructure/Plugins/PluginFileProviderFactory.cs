using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Configuration;
using Microsoft.Extensions.FileProviders;
using System;
using System.IO;
using Mauren.Discord.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Mauren.Discord.Infrastructure.Plugins;

/// <inheritdoc/>
internal class PluginFileProviderFactory : IPluginFileProviderFactory
{
    /// <summary>
    /// Options provider supplying the configured plugin directory path.
    /// </summary>
    private readonly IOptionsProvider<BotOptions> _optionsProvider;

    /// <summary>
    /// Keyed configuration <see cref="IFileProvider"/> used to resolve relative plugin paths.
    /// </summary>
    private readonly IFileProvider _fileProvider;

    /// <summary>
    /// A lock object for thread safety.
    /// </summary>
    private readonly Object _lock = new();

    /// <summary>
    /// Initializes a new instance of <see cref="PluginFileProviderFactory"/>.
    /// </summary>
    /// <param name="fileProvider">The keyed <see cref="FileProviderKeys.Config"/> <see cref="IFileProvider"/> used to anchor relative plugin paths.</param>
    /// <param name="optionsProvider">The bot options provider.</param>
    public PluginFileProviderFactory([FromKeyedServices(FileProviderKeys.Config)] IFileProvider fileProvider,
        IOptionsProvider<BotOptions> optionsProvider)
    {
        _fileProvider = fileProvider;
        _optionsProvider = optionsProvider;
    }

    /// <summary>
    /// Gets or sets the normalized directory path associated with <see cref="ExistingProvider"/>.
    /// </summary>
    private String? ExistingPath { get; set; }

    /// <summary>
    /// Gets or sets the cached <see cref="IFileProvider"/> instance for <see cref="ExistingPath"/>.
    /// </summary>
    private IFileProvider? ExistingProvider { get; set; }

    /// <inheritdoc/>
    IFileProvider IPluginFileProviderFactory.GetProvider()
    {
        // Get the current plugin path
        String? configuredPath = _optionsProvider.Current.PluginPath;
        
        // If the current plugin path is null/whitespace
        if (String.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException("Plugin path is not set in the options provider.");
        }

        // Get the root path from the file provider
        String? rootPath = _fileProvider switch
        {
            PhysicalFileProvider physicalFileProvider => physicalFileProvider.Root,
            _ => _fileProvider.GetFileInfo(String.Empty).PhysicalPath,
        };

        // Get the absolute path of the current plugin path (PhysicalFileProvider requires an absolute path)
        String absolutePath = !Path.IsPathRooted(configuredPath) && !String.IsNullOrWhiteSpace(rootPath)
            ? Path.GetFullPath(configuredPath, rootPath)
            : Path.GetFullPath(configuredPath);

        // Lock to prevent race conditions during concurrent access
        lock (_lock)
        {
            // If the current path is the same as the existing path and a provider already exists
            if (absolutePath.Equals(ExistingPath, StringComparison.OrdinalIgnoreCase) &&
                ExistingProvider is { } currentProvider)
            {
                // Return the existing provider
                return currentProvider;
            }

            // If the current path does not exist
            if (!Directory.Exists(absolutePath))
            {
                // Create the directory
                Directory.CreateDirectory(absolutePath);
            }

            // If the existing provider is disposable
            if (ExistingProvider is IDisposable disposableProvider)
            {
                // Dispose the existing provider
                disposableProvider.Dispose();
            }

            // Set the existing path to the current path
            ExistingPath = absolutePath;
            // Set the existing provider to a newly constructed provider
            ExistingProvider = new PhysicalFileProvider(absolutePath);

            // Return the provider
            return ExistingProvider;
        }
    }
}
