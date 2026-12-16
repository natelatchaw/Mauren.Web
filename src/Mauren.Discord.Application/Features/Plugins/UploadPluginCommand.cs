using System;
using System.IO;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <summary>
    /// Represents a command to upload, extract, and load a plugin archive.
    /// </summary>
    /// <param name="FileName">The original file name of the uploaded archive.</param>
    /// <param name="ContentType">The MIME content type of the uploaded file.</param>
    /// <param name="FileStream">The stream containing the uploaded archive data.</param>
    public record UploadPluginCommand(String FileName, String ContentType, Stream FileStream);
}
