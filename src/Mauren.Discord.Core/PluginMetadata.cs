using Microsoft.Extensions.FileProviders;
using System;
using System.Collections.Generic;
using System.IO;

namespace Mauren.Discord.Core
{
    public class PluginMetadata
    {
        public required String Id { get; set; }
        public required String Subpath { get; set; }
        public PluginManifest? Manifest { get; set; }
        public IFileInfo? Icon { get; set; }        
    }

    public class PluginManifest
    {
        public String? Name { get; set; }
        public String? Description { get; set; }
        public Version? Version { get; set; }
        public List<PluginPageManifest> Pages { get; set; }
    }

    public class PluginPageManifest
    {
        public String? Title { get; set; }
        public String? Path { get; set; }
        public String? Icon { get; set; }
    }
}
