using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;

namespace Mauren.Web;

/// <summary>
/// Isolated dependency injection extension methods for overriding <see cref="ForwardedHeadersOptions"/>
/// using the <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> environment variable.
/// </summary>
public static class ForwardedHeadersEnvironmentShimExtensions
{
    /// <summary>
    /// Enables forwarded headers and clears default loopback proxy restrictions when
    /// <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> is <c>true</c>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register the post-configurator in.</param>
    /// <returns>The provided <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddForwardedHeadersEnvironmentShim(this IServiceCollection services)
    {
        services.PostConfigure<ForwardedHeadersOptions>((ForwardedHeadersOptions options) =>
        {
            if (TryGetBoolEnv("ASPNETCORE_FORWARDEDHEADERS_ENABLED", out Boolean enabled) is false)
            {
                return;
            }

            if (enabled)
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                    | ForwardedHeaders.XForwardedProto
                    | ForwardedHeaders.XForwardedHost;

                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            }
            else
            {
                options.ForwardedHeaders = ForwardedHeaders.None;
            }
        });

        return services;
    }

    /// <summary>
    /// Attempts to read and parse a boolean environment variable value.
    /// </summary>
    /// <param name="name">The environment variable name.</param>
    /// <param name="value">When this method returns <c>true</c>, contains the parsed boolean value; otherwise, <c>false</c>.</param>
    /// <returns><c>true</c> if the environment variable is set and parses as a <see cref="Boolean"/>; otherwise, <c>false</c>.</returns>
    private static Boolean TryGetBoolEnv(String name, out Boolean value)
    {
        String? raw = Environment.GetEnvironmentVariable(name);
        if (String.IsNullOrWhiteSpace(raw) is false && Boolean.TryParse(raw.Trim(), out value))
        {
            return true;
        }

        value = default;
        return false;
    }
}
