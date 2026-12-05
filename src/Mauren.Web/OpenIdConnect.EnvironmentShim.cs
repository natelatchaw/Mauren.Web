using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Mauren.Web
{
    /// <summary>
    /// Isolated dependency injection extension methods for overriding OpenID Connect options,
    /// claim mappings, and role mappings using short, flat environment variable names.
    /// </summary>
    public static class OpenIdConnectEnvironmentShimExtensions
    {
        /// <summary>
        /// Overrides OpenID Connect options, claim mappings, and role mappings using short <c>OIDC_*</c>
        /// environment variables.
        /// </summary>
        /// 
        /// <remarks>
        /// <list type="bullet">
        ///   <item>
        ///     <term>Precedence</term>
        ///     <description>
        ///       Applied via <see cref="Microsoft.Extensions.Options.IPostConfigureOptions{TOptions}">post-configuration</see>,
        ///       overriding JSON config files regardless of load order.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <term>Defaults</term>
        ///     <description>
        ///       Unset or whitespace-only environment variables are ignored.
        ///     </description>
        ///   </item>
        /// </list>
        /// 
        /// <para><b>OIDC Options</b></para>
        /// <list type="bullet">
        ///   <item>
        ///     <term><c>OIDC_AUTHORITY</c></term>
        ///     <description><see cref="OpenIdConnectOptions.Authority">Authority</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_CLIENT_ID</c></term>
        ///     <description><see cref="OpenIdConnectOptions.ClientId">ClientId</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_CLIENT_SECRET</c></term>
        ///     <description><see cref="OpenIdConnectOptions.ClientSecret">ClientSecret</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_CALLBACK_PATH</c></term>
        ///     <description><see cref="Microsoft.AspNetCore.Authentication.RemoteAuthenticationOptions.CallbackPath">CallbackPath</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_SIGNED_OUT_CALLBACK_PATH</c></term>
        ///     <description><see cref="OpenIdConnectOptions.SignedOutCallbackPath">SignedOutCallbackPath</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_REQUIRE_HTTPS_METADATA</c></term>
        ///     <description><see cref="OpenIdConnectOptions.RequireHttpsMetadata">RequireHttpsMetadata</see> (<c>true</c>/<c>false</c>)</description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_GET_CLAIMS_FROM_USERINFO</c></term>
        ///     <description><see cref="OpenIdConnectOptions.GetClaimsFromUserInfoEndpoint">GetClaimsFromUserInfoEndpoint</see> (<c>true</c>/<c>false</c>)</description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_MAP_INBOUND_CLAIMS</c></term>
        ///     <description><see cref="OpenIdConnectOptions.MapInboundClaims">MapInboundClaims</see> (<c>true</c>/<c>false</c>)</description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_SCOPES</c></term>
        ///     <description>Comma-separated scopes appended to <see cref="OpenIdConnectOptions.Scope">Scope</see></description>
        ///   </item>
        /// </list>
        /// 
        /// <para><b>Claim Mappings</b></para>
        /// <list type="bullet">
        ///   <item>
        ///     <term><c>OIDC_NAME_CLAIM</c></term>
        ///     <description><see cref="OpenIdConnectClaimMappings.NameClaimType">NameClaimType</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_ROLE_CLAIM</c></term>
        ///     <description><see cref="OpenIdConnectClaimMappings.RoleClaimType">RoleClaimType</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_USER_ID_CLAIM</c></term>
        ///     <description><see cref="OpenIdConnectClaimMappings.UserIdClaimType">UserIdClaimType</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_USER_NAME_CLAIM</c></term>
        ///     <description><see cref="OpenIdConnectClaimMappings.UserNameClaimType">UserNameClaimType</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_EMAIL_CLAIM</c></term>
        ///     <description><see cref="OpenIdConnectClaimMappings.EmailClaimType">EmailClaimType</see></description>
        ///   </item>
        /// </list>
        /// 
        /// <para><b>Role Mappings</b></para>
        /// <list type="bullet">
        ///   <item>
        ///     <term><c>OIDC_ADMIN_ROLES</c></term>
        ///     <description>Comma-separated roles for <see cref="OpenIdConnectRoleMappings.Administrator">Administrator</see></description>
        ///   </item>
        ///   <item>
        ///     <term><c>OIDC_USER_ROLES</c></term>
        ///     <description>Comma-separated roles for <see cref="OpenIdConnectRoleMappings.User">User</see></description>
        ///   </item>
        /// </list>
        /// </remarks>
        /// 
        /// <param name="services">
        /// The <see cref="IServiceCollection">IServiceCollection</see> to register the environment override post-configurators in.
        /// </param>
        /// 
        /// <returns>
        /// The provided <see cref="IServiceCollection">IServiceCollection</see> instance for chaining.
        /// </returns>
        public static IServiceCollection AddOpenIdConnectEnvironmentShim(this IServiceCollection services)
        {
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, (OpenIdConnectOptions options) =>
            {
                if (TryGetEnv("OIDC_AUTHORITY", out String authority))
                    options.Authority = authority;

                if (TryGetEnv("OIDC_CLIENT_ID", out String clientId))
                    options.ClientId = clientId;

                if (TryGetEnv("OIDC_CLIENT_SECRET", out String clientSecret))
                    options.ClientSecret = clientSecret;

                if (TryGetEnv("OIDC_CALLBACK_PATH", out String callbackPath))
                    options.CallbackPath = NormalizePath(callbackPath);

                if (TryGetEnv("OIDC_SIGNED_OUT_CALLBACK_PATH", out String signedOutCallbackPath))
                    options.SignedOutCallbackPath = NormalizePath(signedOutCallbackPath);

                if (TryGetBoolEnv("OIDC_REQUIRE_HTTPS_METADATA", out Boolean requireHttpsMetadata))
                    options.RequireHttpsMetadata = requireHttpsMetadata;

                if (TryGetBoolEnv("OIDC_GET_CLAIMS_FROM_USERINFO", out Boolean getClaimsFromUserInfo))
                    options.GetClaimsFromUserInfoEndpoint = getClaimsFromUserInfo;

                if (TryGetBoolEnv("OIDC_MAP_INBOUND_CLAIMS", out Boolean mapInboundClaims))
                    options.MapInboundClaims = mapInboundClaims;

                if (TryGetListEnv("OIDC_SCOPES", out String[] scopes))
                {
                    foreach (String scope in scopes)
                    {
                        if (options.Scope.Contains(scope) is false)
                        {
                            options.Scope.Add(scope);
                        }
                    }
                }
            });

            services.PostConfigure<OpenIdConnectClaimMappings>((OpenIdConnectClaimMappings mappings) =>
            {
                if (TryGetEnv("OIDC_NAME_CLAIM", out String nameClaim))
                    mappings.NameClaimType = nameClaim;

                if (TryGetEnv("OIDC_ROLE_CLAIM", out String roleClaim))
                    mappings.RoleClaimType = roleClaim;

                if (TryGetEnv("OIDC_USER_ID_CLAIM", out String userIdClaim))
                    mappings.UserIdClaimType = userIdClaim;

                if (TryGetEnv("OIDC_USER_NAME_CLAIM", out String userNameClaim))
                    mappings.UserNameClaimType = userNameClaim;

                if (TryGetEnv("OIDC_EMAIL_CLAIM", out String emailClaim))
                    mappings.EmailClaimType = emailClaim;
            });

            services.PostConfigure<OpenIdConnectRoleMappings>((OpenIdConnectRoleMappings mappings) =>
            {
                if (TryGetListEnv("OIDC_ADMIN_ROLES", out String[] adminRoles))
                    mappings.Administrator = adminRoles;

                if (TryGetListEnv("OIDC_USER_ROLES", out String[] userRoles))
                    mappings.User = userRoles;
            });

            return services;
        }

        private static Boolean TryGetEnv(String name, out String value)
        {
            String? raw = Environment.GetEnvironmentVariable(name);
            if (String.IsNullOrWhiteSpace(raw) is false)
            {
                value = raw.Trim();
                return true;
            }

            value = String.Empty;
            return false;
        }

        private static Boolean TryGetBoolEnv(String name, out Boolean value)
        {
            if (TryGetEnv(name, out String raw) && Boolean.TryParse(raw, out value))
                return true;

            value = default;
            return false;
        }

        private static Boolean TryGetListEnv(String name, out String[] values)
        {
            if (TryGetEnv(name, out String raw))
            {
                String[] parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length > 0)
                {
                    values = parts;
                    return true;
                }
            }

            values = Array.Empty<String>();
            return false;
        }

        private static PathString NormalizePath(String path) =>
            path.StartsWith('/') ? new PathString(path) : new PathString($"/{path}");
    }
}

