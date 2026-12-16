namespace Discord.Net
{
    /// <summary>
    /// Configuration container for Discord.Net client, command, and interaction services.
    /// </summary>
    internal class DiscordNetConfig
    {
        /// <summary>
        /// Gets or sets the configuration for <see cref="Discord.WebSocket.DiscordSocketClient"/>.
        /// </summary>
        public Discord.WebSocket.DiscordSocketConfig? DiscordSocketConfig { get; set; }

        /// <summary>
        /// Gets or sets the configuration for <see cref="Discord.Commands.CommandService"/>.
        /// </summary>
        public Discord.Commands.CommandServiceConfig? CommandServiceConfig { get; set; }

        /// <summary>
        /// Gets or sets the configuration for <see cref="Discord.Interactions.InteractionService"/>.
        /// </summary>
        public Discord.Interactions.InteractionServiceConfig? InteractionServiceConfig { get; set; }
    }
}
