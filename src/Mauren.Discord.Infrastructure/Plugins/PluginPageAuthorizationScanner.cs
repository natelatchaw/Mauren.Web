using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mauren.Discord.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Mauren.Discord.Infrastructure.Plugins;

/// <summary>
/// Scans a plugin entry assembly for routable Razor <c>@page</c> components and extracts their
/// <see cref="AuthorizeAttribute"/> and <see cref="AllowAnonymousAttribute"/> requirements.
/// </summary>
internal static class PluginPageAuthorizationScanner
{
    /// <summary>
    /// Scans <paramref name="entryAssembly"/> for public, non-abstract <see cref="IComponent"/> types
    /// decorated with <see cref="RouteAttribute"/> and returns their authorization metadata.
    /// </summary>
    /// <param name="entryAssembly">The plugin's entry assembly.</param>
    /// <returns>A read-only list of discovered <see cref="PluginPageAuthorization"/> descriptors.</returns>
    public static IReadOnlyList<PluginPageAuthorization> Scan(Assembly entryAssembly)
    {
        List<PluginPageAuthorization> results = [];

        IEnumerable<Type> pageTypes = entryAssembly.GetExportedTypes()
            .Where((Type type) => type is { IsAbstract: false, IsInterface: false }
                && typeof(IComponent).IsAssignableFrom(type));

        foreach (Type pageType in pageTypes)
        {
            RouteAttribute[] routes = pageType.GetCustomAttributes<RouteAttribute>(inherit: false).ToArray();
            if (routes.Length == 0)
            {
                continue;
            }

            Boolean allowAnonymous = pageType.IsDefined(typeof(AllowAnonymousAttribute), inherit: true);
            AuthorizeAttribute[] authorizeAttributes = allowAnonymous
                ? []
                : pageType.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToArray();

            Boolean requiresAuth = allowAnonymous is false && authorizeAttributes.Length > 0;
            String[] policies = authorizeAttributes
                .Select((AuthorizeAttribute attribute) => attribute.Policy)
                .Where((String? policy) => String.IsNullOrWhiteSpace(policy) is false)
                .Distinct(StringComparer.Ordinal)
                .ToArray()!;

            foreach (RouteAttribute route in routes)
            {
                results.Add(new PluginPageAuthorization
                {
                    Route = route.Template,
                    RequiresAuthentication = requiresAuth,
                    Policies = policies,
                });
            }
        }

        return results;
    }
}
