using System;

namespace Mauren.Web
{
    public class OpenIdConnectAuthenticationConfigurationSections
    {
        public const String Root = "OpenIdConnect:Authentication";
        public const String Options = $"{Root}:Options";
        public const String ClaimMappings = $"{Root}:ClaimMappings";

    }

    public class OpenIdConnectAuthorizationConfigurationSections
    {
        public const String Root = "OpenIdConnect:Authorization";
        public const String RoleMappings = $"{Root}:RoleMappings";
    }
}