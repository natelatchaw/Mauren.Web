using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mauren.Discord.Core;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model representing a loaded plugin tile in the web UI.
/// </summary>
public class PluginManifestViewModel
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

    /// <summary>
    /// Gets the validated local relative route path to the plugin's primary entry point page.
    /// </summary>
    public String? Entrypoint { get; init; }

    /// <summary>
    /// Gets the validated navigation pages exposed by the plugin.
    /// </summary>
    public IReadOnlyList<PluginPageViewModel> Pages { get; init; } = [];
}

/// <summary>
/// Projection extensions for <see cref="PluginManifest"/> view models.
/// </summary>
public static class PluginTileExtensions
{
    /// <summary>
    /// Projects a <see cref="PluginManifest"/> into a UI-ready <see cref="PluginManifestViewModel"/>.
    /// </summary>
    /// <param name="pluginManifest">The plugin manifest to project.</param>
    /// <returns>A task containing the projected <see cref="PluginManifestViewModel"/>.</returns>
    public static Task<PluginManifestViewModel> AsViewModel(this PluginManifest pluginManifest)
    {
        try
        {
            String? entrypoint = pluginManifest.Metadata?.Entrypoint is String rawEntrypoint && IsSafeLocalPath(rawEntrypoint)
                ? rawEntrypoint.Trim()
                : null;

            IReadOnlyList<PluginPageViewModel> pages = (pluginManifest.Metadata?.Pages ?? [])
                .Where(page => !String.IsNullOrWhiteSpace(page.Path))
                .Where(page => !String.IsNullOrWhiteSpace(page.Title) && IsSafeLocalPath(page.Path!))
                .Select(page => new PluginPageViewModel
                {
                    Title = page.Title!.Trim(),
                    Path = page.Path!.Trim(),
                    Icon = String.IsNullOrWhiteSpace(page.Icon) ? null : page.Icon.Trim(),
                })
                .ToList();

            PluginManifestViewModel viewModel = new()
            {
                Id = pluginManifest.Id,
                Name = pluginManifest.Metadata?.Name ?? "Not Provided",
                Version = pluginManifest.Metadata?.Version,
                Cover = pluginManifest.Metadata?.Icon?.OriginalString,
                Entrypoint = entrypoint,
                Pages = pages
            };

            return Task.FromResult(viewModel);
        }
        catch (Exception exception)
        {
            return Task.FromException<PluginManifestViewModel>(exception);
        }
    }

    /// <summary>
    /// Determines whether <paramref name="path"/> is a safe local relative route starting with <c>/</c> and not <c>//</c>.
    /// </summary>
    /// <param name="path">The candidate route path.</param>
    /// <returns><see langword="true"/> if the path is safe; otherwise, <see langword="false"/>.</returns>
    private static Boolean IsSafeLocalPath(String path)
    {
        if (String.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        String trimmed = path.Trim();
        return trimmed.StartsWith('/') &&
               !trimmed.StartsWith("//", StringComparison.Ordinal);
    }
}