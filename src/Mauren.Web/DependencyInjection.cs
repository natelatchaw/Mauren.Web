using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using System;
using Mauren.Discord.Application;
using Mauren.Discord.Core;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Mauren.Web;

/// <summary>
/// Dependency injection extension methods for configuring OpenID Connect authentication,
/// role-based authorization, and current user resolution.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers ASP.NET Core Data Protection and configures XML key persistence inside the
    /// <see cref="FileProviderKeys.Config"/> directory.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register Data Protection services in.</param>
    /// <param name="configuration">The application's <see cref="IConfiguration"/>.</param>
    /// <returns>The provided <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddDataProtectionWithKeyManagement(this IServiceCollection services, IConfiguration configuration)
    {
        // Add Data Protection services
        services.AddDataProtection()
            .SetApplicationName("Mauren.Web");

        // Configure Key Management options
        services.AddOptions<KeyManagementOptions>()
            .Configure<IServiceProvider>((keyManagementOptions, serviceProvider) =>
            {
                // Get the keyed IFileProvider service for the config directory
                IFileProvider fileProvider = serviceProvider
                    .GetRequiredKeyedService<IFileProvider>(FileProviderKeys.Config);

                // Get the root directory of the file provider
                String? rootDirectoryPath = fileProvider switch
                {
                    PhysicalFileProvider physicalFileProvider => physicalFileProvider.Root,
                    _ => fileProvider.GetFileInfo(String.Empty).PhysicalPath,
                };

                if (!String.IsNullOrWhiteSpace(rootDirectoryPath))
                {
                    ILoggerFactory loggerFactory = serviceProvider
                        .GetRequiredService<ILoggerFactory>();
                    String keysPath = Path.Combine(rootDirectoryPath, "DataProtection-Keys");
                    DirectoryInfo keysDirectory = Directory.CreateDirectory(keysPath);
                    keyManagementOptions.XmlRepository = new FileSystemXmlRepository(keysDirectory, loggerFactory);
                }
            });

        return services;
    }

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
            options.LoginPath = "/auth/login";
            options.AccessDeniedPath = "/access-denied";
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
                OpenIdConnectClaimMappings claimMapping = monitor.CurrentValue;

                options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.SaveTokens = true;

                options.TokenValidationParameters.NameClaimType = claimMapping.NameClaimType;
                options.TokenValidationParameters.RoleClaimType = claimMapping.RoleClaimType;

                options.ResponseType = OpenIdConnectResponseType.Code;

                if (!options.Scope.Contains(JwtRegisteredClaimNames.Email))
                {
                    options.Scope.Add(JwtRegisteredClaimNames.Email);
                }

                Func<TokenValidatedContext, Task> existingTokenValidated = options.Events.OnTokenValidated;
                options.Events.OnTokenValidated = async (TokenValidatedContext context) =>
                {
                    await existingTokenValidated(context);
                    if (context.Principal?.Identity is ClaimsIdentity identity)
                    {
                        NormalizeRoleClaims(identity, monitor.CurrentValue.RoleClaimType);
                    }
                };

                Func<UserInformationReceivedContext, Task> existingUserInfoReceived = options.Events.OnUserInformationReceived;
                options.Events.OnUserInformationReceived = async (UserInformationReceivedContext context) =>
                {
                    await existingUserInfoReceived(context);
                    if (context.Principal?.Identity is ClaimsIdentity identity)
                    {
                        NormalizeRoleClaims(identity, monitor.CurrentValue.RoleClaimType, context.User.RootElement);
                    }
                };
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
            .Configure<IOptionsMonitor<OpenIdConnectRoleMappings>, ILoggerFactory>((AuthorizationOptions options, IOptionsMonitor<OpenIdConnectRoleMappings> monitor, ILoggerFactory loggerFactory) =>
            {
                ILogger logger = loggerFactory.CreateLogger("Mauren.Web.Authorization");
                OpenIdConnectRoleMappings roleMappings = monitor.CurrentValue;

                String[] adminRoles = NormalizeRoles(roleMappings.Administrator);
                String[] userRoles = NormalizeRoles(roleMappings.User);

                if (adminRoles.Length > 0)
                {
                    options.AddPolicy(Policies.Administrator, (AuthorizationPolicyBuilder builder) =>
                    {
                        builder.RequireRole(adminRoles);
                    });
                }
                else
                {
                    logger.LogWarning(
                        "No roles configured for policy '{Policy}'. Registering fail-closed policy; set OIDC_ADMIN_ROLES or {Section}:Administrator to grant access.",
                        Policies.Administrator,
                        OpenIdConnectAuthorizationConfigurationSections.RoleMappings);

                    options.AddPolicy(Policies.Administrator, (AuthorizationPolicyBuilder builder) =>
                    {
                        builder.RequireAssertion(_ => false);
                    });
                }

                // Administrators inherit standard User policy access.
                String[] effectiveUserRoles = userRoles
                    .Concat(adminRoles)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();

                if (effectiveUserRoles.Length > 0)
                {
                    options.AddPolicy(Policies.User, (AuthorizationPolicyBuilder builder) =>
                    {
                        builder.RequireRole(effectiveUserRoles);
                    });
                }
                else
                {
                    logger.LogWarning(
                        "No roles configured for policy '{Policy}'. Registering fail-closed policy; set OIDC_USER_ROLES or {Section}:User to grant access.",
                        Policies.User,
                        OpenIdConnectAuthorizationConfigurationSections.RoleMappings);

                    options.AddPolicy(Policies.User, (AuthorizationPolicyBuilder builder) =>
                    {
                        builder.RequireAssertion(_ => false);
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

    /// <summary>
    /// Normalizes role/group claims on <paramref name="identity"/> for <paramref name="roleClaimType"/>,
    /// expanding JSON array claim values and extracting string or array payloads from <paramref name="userInfoRoot"/>.
    /// </summary>
    internal static void NormalizeRoleClaims(ClaimsIdentity identity, String roleClaimType, JsonElement? userInfoRoot = null)
    {
        if (String.IsNullOrWhiteSpace(roleClaimType))
        {
            return;
        }

        // Expand any JSON-array-typed role claims already present on the identity (e.g. from ID token).
        List<Claim> jsonArrayClaims = identity.Claims
            .Where(c => String.Equals(c.Type, roleClaimType, StringComparison.Ordinal)
                && String.Equals(c.ValueType, JsonClaimValueTypes.JsonArray, StringComparison.Ordinal))
            .ToList();

        foreach (Claim arrayClaim in jsonArrayClaims)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(arrayClaim.Value);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    identity.RemoveClaim(arrayClaim);
                    foreach (JsonElement element in doc.RootElement.EnumerateArray())
                    {
                        AddRoleClaimIfMissing(identity, roleClaimType, element);
                    }
                }
            }
            catch (JsonException)
            {
                // Leave malformed claim untouched.
            }
        }

        // Extract role/group claims from the UserInfo JSON payload when present.
        if (userInfoRoot is JsonElement root
            && root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(roleClaimType, out JsonElement roleElement))
        {
            if (roleElement.ValueKind == JsonValueKind.String)
            {
                AddRoleClaimIfMissing(identity, roleClaimType, roleElement);
            }
            else if (roleElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement element in roleElement.EnumerateArray())
                {
                    AddRoleClaimIfMissing(identity, roleClaimType, element);
                }
            }
        }
    }

    /// <summary>
    /// Adds a role claim for <paramref name="element"/> to <paramref name="identity"/> when non-empty and not already present.
    /// </summary>
    /// <param name="identity">The claims identity to update.</param>
    /// <param name="roleClaimType">The claim type used for role/group claims.</param>
    /// <param name="element">The JSON element containing the candidate role name.</param>
    private static void AddRoleClaimIfMissing(ClaimsIdentity identity, String roleClaimType, JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            return;
        }

        String? role = element.GetString();
        if (String.IsNullOrWhiteSpace(role))
        {
            return;
        }

        if (!identity.HasClaim(roleClaimType, role))
        {
            identity.AddClaim(new Claim(roleClaimType, role, ClaimValueTypes.String, identity.AuthenticationType));
        }
    }

    /// <summary>
    /// Trims, filters out blank entries, and deduplicates configured role names.
    /// </summary>
    /// <param name="roles">The raw configured role names.</param>
    /// <returns>A normalized array of distinct non-empty role names.</returns>
    private static String[] NormalizeRoles(IEnumerable<String>? roles)
    {
        if (roles is null)
        {
            return Array.Empty<String>();
        }

        return roles
            .Where(r => !String.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}