using Discord.Interactions;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;

namespace Mauren.Discord.Infrastructure.Interactions
{
    /// <summary>
    /// Configuration options for <see cref="InteractionCommandErrorHandler"/>.
    /// </summary>
    internal class InteractionCommandErrorHandlerOptions
    {
        /// <summary>
        /// Gets or sets the mapping of <see cref="InteractionCommandError"/> values to embed metadata.
        /// </summary>
        [ConfigurationKeyName("InteractionCommandErrors")]
        public Dictionary<InteractionCommandError, InteractionCommandErrorMetadata> Metadata { get; set; } = [];
    }

    /// <summary>
    /// Embed presentation metadata for a specific <see cref="InteractionCommandError"/>.
    /// </summary>
    internal class InteractionCommandErrorMetadata
    {
        /// <summary>
        /// Gets or sets the embed title.
        /// </summary>
        [ConfigurationKeyName("Title")]
        public String? Title { get; set; }

        /// <summary>
        /// Gets or sets the embed description.
        /// </summary>
        [ConfigurationKeyName("Description")]
        public String? Description { get; set; }

        /// <summary>
        /// Gets or sets the embed image URI.
        /// </summary>
        [ConfigurationKeyName("ImageUrl")]
        public Uri? ImageUrl { get; set; }
    }
}