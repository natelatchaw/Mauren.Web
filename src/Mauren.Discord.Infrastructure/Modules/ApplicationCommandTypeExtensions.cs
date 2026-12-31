using System;
using Discord;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Infrastructure.Modules;

/// <summary>
/// Extension methods for converting between <see cref="ApplicationCommandType"/> and <see cref="CommandType"/>.
/// </summary>
internal static class ApplicationCommandTypeExtensions
{
    extension(ApplicationCommandType applicationCommandType)
    {
        /// <summary>
        /// Converts a Discord.Net <see cref="ApplicationCommandType"/> to a <see cref="CommandType"/>.
        /// </summary>
        /// <returns>The corresponding <see cref="CommandType"/>.</returns>
        public CommandType AsCommandType() => applicationCommandType switch
        {
            ApplicationCommandType.Slash => CommandType.Slash,
            ApplicationCommandType.User => CommandType.User,
            ApplicationCommandType.Message => CommandType.Message,

            _ => throw new NotSupportedException($"Unknown {nameof(ApplicationCommandType)} '{applicationCommandType}'"),
        };
    }

    extension(CommandType commandType)
    {
        /// <summary>
        /// Converts a <see cref="CommandType"/> to a Discord.Net <see cref="ApplicationCommandType"/>.
        /// </summary>
        /// <returns>The corresponding <see cref="ApplicationCommandType"/>.</returns>
        public ApplicationCommandType AsApplicationCommandType() => commandType switch
        {
            CommandType.Slash => ApplicationCommandType.Slash,
            CommandType.User => ApplicationCommandType.User,
            CommandType.Message => ApplicationCommandType.Message,

            _ => throw new NotSupportedException($"Unknown {nameof(CommandType)} '{commandType}'"),
        };
    }
}
