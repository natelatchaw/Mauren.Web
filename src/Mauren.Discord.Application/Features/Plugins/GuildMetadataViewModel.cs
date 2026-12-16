using Discord;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Features.Plugins
{
    /// <summary>
    /// View model representing metadata for a Discord guild in the plugins feature.
    /// </summary>
    public class GuildMetadataViewModel
    {
        /// <summary>
        /// Gets the unique identifier of the guild.
        /// </summary>
        public required UInt64 Id { get; init; }

        /// <summary>
        /// Gets the guild's name.
        /// </summary>
        public String? Name { get; init; }

        /// <summary>
        /// Gets an image/icon representing the guild.
        /// </summary>
        public String? IconUrl { get; init; }

        /// <summary>
        /// Gets the member count of the guild.
        /// </summary>
        public Int32 MemberCount { get; init; }
    }

    /// <summary>
    /// Extension methods for projecting <see cref="IGuild"/> instances to plugin guild view models.
    /// </summary>
    public static class GuildMetadataViewModelExtensions
    {
        /// <summary>
        /// Projects an <see cref="IGuild"/> into a <see cref="GuildMetadataViewModel"/>.
        /// </summary>
        /// <param name="guild">The guild to project.</param>
        /// <returns>A task containing the projected <see cref="GuildMetadataViewModel"/>.</returns>
        public static async Task<GuildMetadataViewModel> AsViewModel(this IGuild guild)
        {
            IReadOnlyCollection<IGuildUser> users = await guild.GetUsersAsync();
            IEnumerable<IGuildUser> members = users.Where((IGuildUser user) => user.IsBot is false);
            GuildMetadataViewModel result = new GuildMetadataViewModel
            {
                Id = guild.Id,
                Name = guild.Name,
                IconUrl = guild.IconUrl,
                MemberCount = members.Count(),
            };
            return result;
        }
    }
}
