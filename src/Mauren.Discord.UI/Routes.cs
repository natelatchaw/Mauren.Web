namespace Mauren.Discord.UI
{
    /// <summary>
    /// Defines route constants for the Discord UI endpoints and pages.
    /// </summary>
    public static class Routes
    {
        /// <summary>
        /// The root route prefix for all Discord UI routes.
        /// </summary>
        const String Root = "/discord";

        /// <summary>
        /// Routes related to Discord configuration.
        /// </summary>
        public static class Configuration
        {
            /// <summary>
            /// The root route prefix for configuration routes.
            /// </summary>
            const String Root = $"{Routes.Root}/configuration";

            /// <summary>
            /// Route for the Discord configuration status endpoint.
            /// </summary>
            public const String Status = $"{Configuration.Root}/status";

            /// <summary>
            /// Route for the Discord bot token configuration endpoint.
            /// </summary>
            public const String Token = $"{Configuration.Root}/token";
        }

        /// <summary>
        /// Routes related to the Discord connection state.
        /// </summary>
        public static class Connection
        {
            /// <summary>
            /// The root route prefix for connection routes.
            /// </summary>
            const String Root = $"{Routes.Root}/connection";

            /// <summary>
            /// Route for the Discord connection status endpoint.
            /// </summary>
            public const String Status = $"{Connection.Root}/status";

            /// <summary>
            /// Route for the connected Discord guilds endpoint.
            /// </summary>
            public const String Guilds = $"{Connection.Root}/guilds";
        }

        /// <summary>
        /// Routes related to Discord plugin management.
        /// </summary>
        public static class Plugins
        {
            /// <summary>
            /// The root route prefix for plugin routes.
            /// </summary>
            const String Root = $"{Routes.Root}/plugins";

            /// <summary>
            /// Route for the plugin storage location endpoint.
            /// </summary>
            public const String Location = $"{Plugins.Root}/location";

            /// <summary>
            /// Route for the installed plugins endpoint.
            /// </summary>
            public const String Installed = $"{Plugins.Root}/installed";

            /// <summary>
            /// Route for the plugin upload endpoint.
            /// </summary>
            public const String Upload = $"{Plugins.Root}/upload";

            /// <summary>
            /// Route for the plugin commands endpoint.
            /// </summary>
            public const String Commands = $"{Plugins.Root}/commands";
        }
    }
}
