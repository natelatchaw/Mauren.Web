using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Configuration;
using Microsoft.Extensions.FileProviders;
using System;
using System.IO;

namespace Mauren.Discord.Infrastructure.Plugins
{
    /// <inheritdoc/>
    internal class PluginFileProviderFactory : IPluginFileProviderFactory
    {
        /// <summary>
        /// Options provider supplying the configured plugin directory path.
        /// </summary>
        private readonly IOptionsProvider<BotOptions> _optionsProvider;

        /// <summary>
        /// A lock object for thread safety.
        /// </summary>
        private readonly Object _lock = new();

        /// <summary>
        /// Initializes a new instance of <see cref="PluginFileProviderFactory"/>.
        /// </summary>
        /// <param name="optionsProvider">The bot options provider.</param>
        public PluginFileProviderFactory(IOptionsProvider<BotOptions> optionsProvider)
        {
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
            // If the current plugin path is null/whitespace
            if (String.IsNullOrWhiteSpace(_optionsProvider.Current.PluginPath))
            {
                throw new InvalidOperationException("Plugin path is not set in the options provider.");
            }

            // Get the absolute path of the current plugin path (PhysicalFileProvider requires an absolute path)
            String absolutePath = Path.GetFullPath(_optionsProvider.Current.PluginPath);

            // Lock to prevent race conditions during concurrent access
            lock (_lock)
            {
                // If the current path is the same as the existing path and a provider already exists
                if (absolutePath.Equals(ExistingPath, StringComparison.OrdinalIgnoreCase) && ExistingProvider is IFileProvider currentProvider)
                {
                    // Return the existing provider
                    return currentProvider;
                }

                // If the current path does not exist
                if (Directory.Exists(absolutePath) is false)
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
}
