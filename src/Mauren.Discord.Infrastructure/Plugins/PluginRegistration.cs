using Microsoft.Extensions.FileProviders;
using System;

namespace Mauren.Discord.Infrastructure.Plugins
{
    /// <summary>
    /// Represents a loaded plugin assembly registration and its directory subpath.
    /// </summary>
    internal class PluginRegistration
    {
        /// <summary>
        /// Gets or sets the unique plugin context identifier.
        /// </summary>
        public required String Id { get; set; }

        /// <summary>
        /// Gets or sets the relative plugin directory subpath.
        /// </summary>
        public required String Subpath { get; set; }

        /// <summary>
        /// Gets or sets the file metadata for the loaded plugin assembly.
        /// </summary>
        public required IFileInfo FileInfo { get; set; }
    }

}
