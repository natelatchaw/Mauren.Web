using System;
using System.Collections.Generic;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Root options model persisted to <c>commands.json</c> containing all local command overrides.
/// </summary>
public sealed class CommandManagementOptions
{
    /// <summary>
    /// Gets or sets the map of command state keys to their persisted <see cref="CommandOverrideEntry"/> values.
    /// </summary>
    public Dictionary<String, CommandOverrideEntry> Commands { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
