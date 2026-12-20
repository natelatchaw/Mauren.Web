using System;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a query to retrieve navigation metadata for loaded plugins that expose a user-facing entrypoint.
/// </summary>
public readonly record struct GetUserPluginsQuery;

/// <summary>
/// Represents a plugin navigation item exposed to non-administrative users.
/// </summary>
/// <param name="Name">The display name of the plugin.</param>
/// <param name="Entrypoint">The relative route path to the plugin's primary page.</param>
/// <param name="Icon">The optional cover icon URI for the plugin.</param>
public sealed record UserPluginNavigationItem(String Name, String Entrypoint, Uri? Icon);
