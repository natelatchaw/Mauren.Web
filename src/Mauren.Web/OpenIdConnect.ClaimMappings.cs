using Microsoft.IdentityModel.JsonWebTokens;
using System;
using System.Security.Claims;

namespace Mauren.Web
{
    /// <summary>
    /// Configures claim type mappings for OpenID Connect authentication.
    /// </summary>
    public sealed class OpenIdConnectClaimMappings
    {
        /// <summary>
        /// Gets or sets the claim type used for the user's display name.
        /// </summary>
        public String NameClaimType { get; set; } = JwtRegisteredClaimNames.Name;

        /// <summary>
        /// Gets or sets the claim type used for the user's roles.
        /// </summary>
        public String RoleClaimType { get; set; } = ClaimsIdentity.DefaultRoleClaimType;

        /// <summary>
        /// Gets or sets the claim type used for the user's unique identifier.
        /// </summary>
        public String UserIdClaimType { get; set; } = JwtRegisteredClaimNames.Sub;

        /// <summary>
        /// Gets or sets the claim type used for the user's username.
        /// </summary>
        public String UserNameClaimType { get; set; } = "preferred_username";

        /// <summary>
        /// Gets or sets the claim type used for the user's email address.
        /// </summary>
        public String EmailClaimType { get; set; } = JwtRegisteredClaimNames.Email;
    }
}