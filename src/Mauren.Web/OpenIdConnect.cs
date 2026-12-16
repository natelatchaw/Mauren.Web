using System;

namespace Mauren.Web
{
    /// <summary>
    /// Defines configuration section names for OpenID Connect authentication.
    /// </summary>
    public class OpenIdConnectAuthenticationConfigurationSections
    {
        /// <summary>
        /// The root configuration section for OpenID Connect authentication.
        /// </summary>
        public const String Root = "OpenIdConnect:Authentication";

        /// <summary>
        /// The configuration section for OpenID Connect options.
        /// </summary>
        public const String Options = $"{Root}:Options";

        /// <summary>
        /// The configuration section for OpenID Connect claim mappings.
        /// </summary>
        public const String ClaimMappings = $"{Root}:ClaimMappings";
    }

    /// <summary>
    /// Defines configuration section names for OpenID Connect authorization.
    /// </summary>
    public class OpenIdConnectAuthorizationConfigurationSections
    {
        /// <summary>
        /// The root configuration section for OpenID Connect authorization.
        /// </summary>
        public const String Root = "OpenIdConnect:Authorization";

        /// <summary>
        /// The configuration section for OpenID Connect role mappings.
        /// </summary>
        public const String RoleMappings = $"{Root}:RoleMappings";
    }
}