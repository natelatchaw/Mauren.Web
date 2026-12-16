using System;
using System.Collections.Generic;

namespace Mauren.Discord.Core
{
    /// <summary>
    /// Represents a loaded plugin's host identity and parsed <c>plugin.json</c> metadata.
    /// </summary>
    public class PluginManifest
    {
        /// <summary>
        /// Gets the unique plugin context identifier.
        /// </summary>
        public required String Id { get; init; }

        /// <summary>
        /// Gets the virtual directory subpath of the plugin under the plugins root.
        /// </summary>
        public required String Subpath { get; init; }

        /// <summary>
        /// Gets the parsed <c>plugin.json</c> metadata, or <see langword="null"/> if absent or invalid.
        /// </summary>
        public PluginMetadata? Metadata { get; init; }
    }

    /// <summary>
    /// Represents the deserialized contents of a plugin's <c>plugin.json</c> file.
    /// </summary>
    public class PluginMetadata
    {
        /// <summary>
        /// Gets the human-readable display name of the plugin.
        /// </summary>
        public String? Name { get; init; }

        /// <summary>
        /// Gets the human-readable summary of the plugin.
        /// </summary>
        public String? Description { get; init; }

        /// <summary>
        /// Gets the plugin version.
        /// </summary>
        public Version? Version { get; init; }

        /// <summary>
        /// Gets the resolved cover icon URI (<c>data:</c> or <c>https:</c>).
        /// </summary>
        public Uri? Icon { get; init; }

        /// <summary>
        /// Gets the navigation page entries declared by the plugin.
        /// </summary>
        public IReadOnlyList<PluginPageMetadata> Pages { get; init; } = [];
    }

    /// <summary>
    /// Represents a single navigation page entry declared in <c>plugin.json</c>.
    /// </summary>
    public class PluginPageMetadata
    {
        /// <summary>
        /// Gets the display title for the navigation link.
        /// </summary>
        public String? Title { get; init; }

        /// <summary>
        /// Gets the local relative route path for the page.
        /// </summary>
        public String? Path { get; init; }

        /// <summary>
        /// Gets the optional Bootstrap Icons name without the <c>bi-</c> prefix.
        /// </summary>
        public String? Icon { get; init; }
    }
}
