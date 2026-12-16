using Mauren.Discord.Core;
using Microsoft.Extensions.FileProviders;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins
{
    public class PluginMetadataViewModel
    {
        /// <summary>
        /// Gets the unique identifier of the plugin.
        /// </summary>
        public required String Id { get; init; }

        /// <summary>
        /// Gets the plugin's name.
        /// </summary>
        public required String Name { get; init; }

        /// <summary>
        /// Gets an image/icon URL representing the plugin (in data:image/png;base64 format).
        /// </summary>
        public String? Cover { get; init; }

        /// <summary>
        /// The plugin's version.
        /// </summary>
        public Version? Version { get; init; }

        public IReadOnlyList<PluginPageViewModel> Pages { get; init; } = [];
    }

    public static class PluginTileExtensions
    {
        public static async Task<PluginMetadataViewModel> AsViewModel(this PluginMetadata pluginMetadata)
        {
            String? base64String = pluginMetadata.Icon switch
            {
                IFileInfo icon => await GetBase64StringAsync(icon),
                _ => null,
            };
            String? imageSrc = base64String switch
            {
                String value => String.Join(',', "data:image/png;base64", value),
                _ => null,
            };

            IReadOnlyList<PluginPageViewModel> pages = (pluginMetadata.Manifest?.Pages ?? [])
                .Where((PluginPageManifest page) =>
                    String.IsNullOrWhiteSpace(page.Title) is false && IsSafeLocalPath(page.Path))
                .Select((PluginPageManifest page) => new PluginPageViewModel
                {
                    Title = page.Title!.Trim(),
                    Path = page.Path!.Trim(),
                    Icon = String.IsNullOrWhiteSpace(page.Icon) ? null : page.Icon.Trim(),
                })
                .ToList();

            PluginMetadataViewModel viewModel = new()
            {
                Id = pluginMetadata.Id,
                Name = pluginMetadata.Manifest?.Name ?? "Not Provided",
                Version = pluginMetadata.Manifest?.Version,
                Cover = imageSrc,
                Pages = pages
            };

            return viewModel;
        }

        private static Boolean IsSafeLocalPath(String path)
        {
            if (String.IsNullOrWhiteSpace(path))
                return false;
            String trimmed =  path.Trim();
            return trimmed.StartsWith('/') &&
                   trimmed.StartsWith("//", StringComparison.Ordinal) is false;
        }

        static async Task<String?> GetBase64StringAsync(IFileInfo icon)
        {
            try
            {
                // Construct a new memory stream
                using MemoryStream memoryStream = new();

                // Create a stream from the provided icon file information
                await using Stream stream = icon.CreateReadStream();
                // Copy the icon's stream to the memory stream
                await stream.CopyToAsync(memoryStream);

                Byte[] bytes = memoryStream.ToArray();
                return Convert.ToBase64String(bytes);
            }
            catch
            {
                return null;
            }
        }
    }
}