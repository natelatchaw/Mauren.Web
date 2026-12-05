namespace Mauren.Discord.UI
{
    public static class Routes
    {
        const String Root = "/discord";

        public static class Configuration
        {
            const String Root = $"{Routes.Root}/configuration";

            public const String Status = $"{Configuration.Root}/status";
            public const String Token = $"{Configuration.Root}/token";
        }

        public static class Connection
        {
            const String Root = $"{Routes.Root}/connection";

            public const String Status = $"{Connection.Root}/status";
            public const String Guilds = $"{Connection.Root}/guilds";
        }

        public static class Plugins
        {
            const String Root = $"{Routes.Root}/plugins";

            public const String Location = $"{Plugins.Root}/location";
            public const String Installed = $"{Plugins.Root}/installed";
            public const String Upload = $"{Plugins.Root}/upload";
            public const String Commands = $"{Plugins.Root}/commands";
        }
    }
}
