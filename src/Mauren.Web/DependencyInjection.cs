using Mauren.Discord.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.Linq;

namespace Mauren.Web
{
    /// <summary>
    /// Dependency injection extension methods for configuring OpenID Connect authentication,
    /// role-based authorization, and current user resolution.
    /// </summary>
    public static class DependencyInjection
    {
        /// <summary>
        /// Registers Cookie and OpenID Connect authentication services and binds OIDC options and
        /// claim mappings from <paramref name="configuration"/>.
        /// </summary>
        /// 
        /// <remarks>
        /// <list type="bullet">
        ///   <item>
        ///     <term>Schemes</term>
        ///     <description>
        ///       Uses <see cref="CookieAuthenticationDefaults.AuthenticationScheme">Cookies</see> for sign-in
        ///       and <see cref="OpenIdConnectDefaults.AuthenticationScheme">OpenIdConnect</see> for challenges.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <term>Flow &amp; Tokens</term>
        ///     <description>
        ///       Uses the authorization code flow, persists tokens, and ensures the <c>email</c> scope is requested.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <term>Options Binding</term>
        ///     <description>
        ///       Binds <see cref="OpenIdConnectOptions">OpenIdConnectOptions</see> from
        ///       <c>Authentication:OpenIdConnect:Options</c>.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <term>Claim Mappings</term>
        ///     <description>
        ///       Binds <see cref="OpenIdConnectClaimMappings">OpenIdConnectClaimMappings</see> from
        ///       <c>Authentication:OpenIdConnect:ClaimMappings</c> and applies name/role claim types to
        ///       <see cref="OpenIdConnectOptions.TokenValidationParameters">TokenValidationParameters</see>.
        ///     </description>
        ///   </item>
        /// </list>
        /// </remarks>
        /// 
        /// <param name="services">
        /// The <see cref="IServiceCollection">IServiceCollection</see> to register authentication services in.
        /// </param>
        /// 
        /// <param name="configuration">
        /// The application's <see cref="IConfiguration">IConfiguration</see> containing the OpenID Connect sections.
        /// </param>
        /// 
        /// <returns>
        /// The provided <see cref="IServiceCollection">IServiceCollection</see> instance for chaining.
        /// </returns>
        public static IServiceCollection AddOpenIdConnectAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            AuthenticationBuilder authenticationBuilder = services.AddAuthentication((AuthenticationOptions options) =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            });

            authenticationBuilder.AddCookie((CookieAuthenticationOptions options) =>
            {

            });

            authenticationBuilder.AddOpenIdConnect();

            IConfigurationSection optionsSection = configuration.GetSection(OpenIdConnectAuthenticationConfigurationSections.Options);
            services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
                .Bind(optionsSection);

            IConfigurationSection claimMappingSection = configuration.GetSection(OpenIdConnectAuthenticationConfigurationSections.ClaimMappings);
            services.AddOptions<OpenIdConnectClaimMappings>()
                .Bind(claimMappingSection);

            services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
                .Configure<IOptionsMonitor<OpenIdConnectClaimMappings>>((OpenIdConnectOptions options, IOptionsMonitor<OpenIdConnectClaimMappings> monitor) =>
                {
                    var claimMapping = monitor.CurrentValue;

                    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.SaveTokens = true;

                    options.TokenValidationParameters.NameClaimType = claimMapping.NameClaimType;
                    options.TokenValidationParameters.RoleClaimType = claimMapping.RoleClaimType;

                    options.ResponseType = OpenIdConnectResponseType.Code;

                    if (options.Scope.Contains(JwtRegisteredClaimNames.Email) is false)
                    {
                        options.Scope.Add(JwtRegisteredClaimNames.Email);
                    }
                });

            return services;
        }

        /// <summary>
        /// Registers authorization services and configures role-based policies from OpenID Connect
        /// role mappings in <paramref name="configuration"/>.
        /// </summary>
        /// 
        /// <remarks>
        /// <list type="bullet">
        ///   <item>
        ///     <term>Role Mappings</term>
        ///     <description>
        ///       Binds <see cref="OpenIdConnectRoleMappings">OpenIdConnectRoleMappings</see> from
        ///       <c>Authorization:OpenIdConnect:RoleMappings</c>.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <term>Policies</term>
        ///     <description>
        ///       Registers <see cref="Policies.Administrator">Administrator</see> and
        ///       <see cref="Policies.User">User</see> policies requiring membership in the mapped roles.
        ///     </description>
        ///   </item>
        /// </list>
        /// </remarks>
        /// 
        /// <param name="services">
        /// The <see cref="IServiceCollection">IServiceCollection</see> to register authorization services in.
        /// </param>
        /// 
        /// <param name="configuration">
        /// The application's <see cref="IConfiguration">IConfiguration</see> containing the role mapping section.
        /// </param>
        /// 
        /// <returns>
        /// The provided <see cref="IServiceCollection">IServiceCollection</see> instance for chaining.
        /// </returns>
        public static IServiceCollection AddOpenIdConnectAuthorization(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddAuthorization();

            IConfigurationSection section = configuration.GetSection(OpenIdConnectAuthorizationConfigurationSections.RoleMappings);
            services.Configure<OpenIdConnectRoleMappings>(section)
                .AddOptions<AuthorizationOptions>()
                .Configure<IOptionsMonitor<OpenIdConnectRoleMappings>>((AuthorizationOptions options, IOptionsMonitor<OpenIdConnectRoleMappings> monitor) =>
                {
                    OpenIdConnectRoleMappings roleMappings = monitor.CurrentValue;
                    if (roleMappings.Administrator is not null && roleMappings.Administrator.Any())
                    {
                        options.AddPolicy(Policies.Administrator, (AuthorizationPolicyBuilder builder) =>
                        {
                            builder.RequireRole(roleMappings.Administrator);
                        });
                    }
                    if (roleMappings.User is not null && roleMappings.User.Any())
                    {
                        options.AddPolicy(Policies.User, (AuthorizationPolicyBuilder builder) =>
                        {
                            builder.RequireRole(roleMappings.User);
                        });
                    }
                });

            return services;
        }

        /// <summary>
        /// Registers HTTP context access and a scoped <see cref="ICurrentUser">ICurrentUser</see>
        /// implementation for reading the authenticated user's claims.
        /// </summary>
        /// 
        /// <remarks>
        /// <list type="bullet">
        ///   <item>
        ///     <term>HTTP Context</term>
        ///     <description>Registers <see cref="Microsoft.AspNetCore.Http.IHttpContextAccessor">IHttpContextAccessor</see>.</description>
        ///   </item>
        ///   <item>
        ///     <term>Current User</term>
        ///     <description>Registers <typeparamref name="TCurrentUser"/> as scoped <see cref="ICurrentUser">ICurrentUser</see>.</description>
        ///   </item>
        /// </list>
        /// </remarks>
        /// 
        /// <typeparam name="TCurrentUser">
        /// The concrete <see cref="ICurrentUser">ICurrentUser</see> implementation type to register.
        /// </typeparam>
        /// 
        /// <param name="services">
        /// The <see cref="IServiceCollection">IServiceCollection</see> to register the current user service in.
        /// </param>
        /// 
        /// <returns>
        /// The provided <see cref="IServiceCollection">IServiceCollection</see> instance for chaining.
        /// </returns>
        public static IServiceCollection AddCurrentUser<TCurrentUser>(this IServiceCollection services)
            where TCurrentUser : class, ICurrentUser
        {
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUser, TCurrentUser>();

            return services;
        }
    }
}