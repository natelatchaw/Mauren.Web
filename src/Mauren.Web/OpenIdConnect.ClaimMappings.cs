using Microsoft.IdentityModel.JsonWebTokens;
using System;
using System.Security.Claims;

namespace Mauren.Web
{
    public sealed class OpenIdConnectClaimMappings
    {
        public String NameClaimType { get; set; } = JwtRegisteredClaimNames.Name;
        public String RoleClaimType { get; set; } = ClaimsIdentity.DefaultRoleClaimType;
        public String UserIdClaimType { get; set; } = JwtRegisteredClaimNames.Sub;
        public String UserNameClaimType { get; set; } = "preferred_username";
        public String EmailClaimType { get; set; } = JwtRegisteredClaimNames.Email;
    }
}