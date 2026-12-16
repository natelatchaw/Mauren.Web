using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace Mauren.Discord.Infrastructure.Plugins;

/// <summary>
/// Parses <c>plugin.json</c> manifests and resolves plugin-scoped or <c>https://</c> icon URIs.
/// </summary>
internal sealed class JsonManifestParser : IManifestParser
{
    /// <summary>
    /// Maximum icon byte size for data: encoding
    /// </summary>
    private const Int64 MaxIconBytes = 2 * 1024 * 1024;
    
    /// <summary>
    /// Canonical filename for plugin manifests
    /// </summary>
    private const String ManifestFilename = "plugin.json";
    
    /// <summary>
    /// Canonical filename for icon image
    /// </summary>
    private const String IconFilename = "icon.png";

    /// <summary>
    /// Maps allowed local icon file extensions to their MIME types.
    /// </summary>
    private static readonly IReadOnlyDictionary<String, String> AllowedMimeTypes =
        new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
        };

    /// <summary>
    /// Logger instance for manifest parsing and icon resolution diagnostics.
    /// </summary>
    private readonly ILogger<JsonManifestParser> _logger;

    /// <summary>
    /// JSON serializer options configured for case-insensitive manifest deserialization.
    /// </summary>
    private readonly JsonSerializerOptions _serializerOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="JsonManifestParser"/>.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    public JsonManifestParser(ILogger<JsonManifestParser> logger)
    {
        _logger = logger;
        _serializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }
    
    /// <inheritdoc/>
    async Task<PluginMetadata?> IManifestParser.ParseMetadataAsync(IFileProvider fileProvider, String subpath,
        CancellationToken cancellationToken)
    {
        // Get the expected path of the manifest JSON file
        String manifestPath = String.Join('/', subpath, ManifestFilename);
        // Get the file information for the manifest JSON file
        IFileInfo manifestFile = fileProvider.GetFileInfo(manifestPath);
        
        // Initialize metadata variable
        PluginMetadata? rawMetadata = null;
        // If the manifest file exists
        if (manifestFile.Exists)
        {
            // Try to deserialize the manifest file
            try
            {
                // Open a read stream for the manifest JSON file
                await using Stream stream = manifestFile.CreateReadStream();
                // Deserialize the manifest file stream to a plugin manifest instance
                rawMetadata = await JsonSerializer
                    .DeserializeAsync<PluginMetadata>(stream, _serializerOptions, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.Log(LogLevel.Debug, exception, "Failed to parse {Filename} at '{Subpath}'",
                        ManifestFilename,
                        subpath);
                }
            }
        }

        // If the deserialized metadata is null
        if (rawMetadata is null)
            return null;
        
        // Try to resolve the manifest icon from metadata Uri
        Uri? resolvedIcon = await (this as IManifestParser)
            .ResolveIconAsync(fileProvider, subpath, rawMetadata.Icon, cancellationToken)
            .ConfigureAwait(false);

        return new PluginMetadata
        {
            Name = rawMetadata.Name,
            Description = rawMetadata.Description,
            Version = rawMetadata.Version,
            Icon = resolvedIcon,
            Pages = rawMetadata.Pages,
        };
    }

    /// <inheritdoc/>
    async Task<Uri?> IManifestParser.ResolveIconAsync(IFileProvider fileProvider, String subpath, Uri? iconReference,
        CancellationToken cancellationToken)
    {
        // Get the icon string candidate, falling back to conventional 'icon.png'
        String candidate = String.IsNullOrWhiteSpace(iconReference?.OriginalString)
            ? IconFilename
            : iconReference.OriginalString.Trim();
        
        // Check for an absolute Uri
        if (Uri.TryCreate(candidate, UriKind.Absolute, out Uri? externalUri))
        {
            // Allow 'https://' only
            return externalUri.Scheme.Equals(Uri.UriSchemeHttps)
                ? externalUri
                : null;
        }
        
        // Check for a relative path (e.g., "./plugin-icon.png")
        if (!TryNormalizeRelativePath(candidate, out String? normalizedPath, out String? mimeType))
        {
            return null;
        }

        // Get the expected path of the icon file
        String iconPath = String.Join('/', subpath, normalizedPath);
        // Get the file information for the icon file
        IFileInfo iconFile = fileProvider.GetFileInfo(iconPath);
        
        // Initialize icon Uri
        Uri? icon = null;
        // If the icon file exists, is not a directory, and meets/is under than the defined maximum size
        if (iconFile is { Exists: true, IsDirectory: false, Length: <= MaxIconBytes })
        {
            // Try to deserialize the icon file
            try
            {
                using MemoryStream memoryStream = new();
                // Open a read stream for the icon file
                await using Stream stream = iconFile.CreateReadStream();
                // Copy the icon file stream to the memory stream
                await stream.CopyToAsync(memoryStream, cancellationToken).ConfigureAwait(false);

                // If the memory stream length is larger than the maximum allowed size
                if (memoryStream.Length > MaxIconBytes)
                    throw new InvalidOperationException(
                        $"Icon '{iconFile.PhysicalPath}' filesize is larger than the allowed limit: {MaxIconBytes}");

                // Convert the memory stream to Base64 encoding
                String base64 = Convert.ToBase64String(memoryStream.ToArray());
                // Assemble data Uri
                icon = new Uri($"data:{mimeType};base64,{base64}", UriKind.Absolute);
            }
            catch (Exception exception)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.Log(LogLevel.Debug, exception, "Failed to read icon '{iconPath}'", iconPath);
                }

                return null;
            }
        }

        // Return the icon Uri
        return icon;
    }

    /// <summary>
    /// Validates and normalizes a plugin-scoped relative icon path and resolves its allowed MIME type.
    /// </summary>
    /// <param name="rawPath">The raw path string from <c>plugin.json</c>.</param>
    /// <param name="normalizedPath">When this method returns <see langword="true"/>, contains the normalized relative path.</param>
    /// <param name="mimeType">When this method returns <see langword="true"/>, contains the resolved image MIME type.</param>
    /// <returns><see langword="true"/> if the path is safe and has an allowed image extension; otherwise, <see langword="false"/>.</returns>
    private static Boolean TryNormalizeRelativePath(String rawPath, 
        [NotNullWhen(true)] out String? normalizedPath,
        [NotNullWhen(true)] out String? mimeType)
    {
        normalizedPath = null;
        mimeType = null;

        // Normalize path separators
        String path = rawPath.Replace('\\', '/');
        // Strip out relative directory path segments
        while (path.StartsWith("./", StringComparison.Ordinal))
        {
            path = path[2..];
        }

        // Reject rooted paths, drive letters/schemes and empty strings
        if (String.IsNullOrWhiteSpace(path) ||
            path.StartsWith('/') ||
            path.Contains(':'))
        {
            return false;
        }

        // Reject traversal ("..") or empty segments ("segment//segment")
        String[] segments = path.Split('/');
        foreach (String segment in segments)
        {
            if (segment is "" or "." or "..")
                return false;
        }

        // Get the file extension from the path
        String extension = Path.GetExtension(path);
        // Reject MIME types not explicitly defined in the allowlist
        if (!AllowedMimeTypes.TryGetValue(extension, out String? resolvedMimeType))
        {
            return false;
        }

        normalizedPath = path;
        mimeType = resolvedMimeType;
        return true;
    }
}