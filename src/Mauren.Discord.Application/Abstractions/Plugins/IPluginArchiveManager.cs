using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Abstractions.Plugins
{
    /// <summary>
    /// Manages the extraction and deletion of plugin archives on disk.
    /// </summary>
    public interface IPluginArchiveManager
    {
        /// <summary>
        /// Extracts an uploaded zip stream into a specific subdirectory within the plugin directory.
        /// </summary>
        /// 
        /// <param name="stream">
        /// The raw stream of the uploaded archive.
        /// </param>
        /// 
        /// <param name="cancellationToken">
        /// A token to monitor for cancellation requests.
        /// </param>
        /// 
        /// <returns>
        /// A <see cref="Task"/> that represents the asynchronous extraction operation, 
        /// containing the relative subpath of the newly created plugin directory.
        /// </returns>
        Task<String> ExtractArchiveAsync(Stream stream, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes an extracted plugin's subdirectory from the plugin directory.
        /// </summary>
        /// 
        /// <param name="subpath">
        /// The relative subpath of the plugin directory to delete.
        /// </param>
        /// 
        /// <param name="cancellationToken">
        /// A token to monitor for cancellation requests.
        /// </param>
        /// 
        /// <returns>
        /// A <see cref="Task"/> that represents the asynchronous delete operation.
        /// </returns>
        Task DeleteArchiveAsync(String subpath, CancellationToken cancellationToken = default);
    }
}
