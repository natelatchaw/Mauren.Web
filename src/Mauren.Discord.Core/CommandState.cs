using System;
using System.Collections.Generic;

namespace Mauren.Discord.Core;

/// <summary>
/// Specifies the preferred deployment scope for a Discord application command.
/// </summary>
public enum CommandScopePolicy
{
    /// <summary>
    /// No explicit scope preference has been configured.
    /// </summary>
    Unspecified,

    /// <summary>
    /// The command is intended for global deployment across all guilds.
    /// </summary>
    Global,

    /// <summary>
    /// The command is intended for deployment to specific guilds only.
    /// </summary>
    Guild,
}

/// <summary>
/// Identifies a loaded Discord command or subcommand within a plugin assembly.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the command.</param>
/// <param name="CommandType">The Discord application command category.</param>
/// <param name="CommandName">The top-level command or slash group name.</param>
/// <param name="SubCommandName">The optional subcommand name when nested under a slash group.</param>
public sealed record CommandMetadata(
    String AssemblyName,
    CommandType CommandType,
    String CommandName,
    String? SubCommandName);

/// <summary>
/// Persists local administrative overrides for a single Discord command or subcommand.
/// </summary>
public sealed class CommandOverrideEntry
{
    /// <summary>
    /// Gets or sets a value indicating whether the command is disabled locally.
    /// </summary>
    public Boolean IsDisabledLocally { get; set; }

    /// <summary>
    /// Gets or sets the optional administrative reason why the command was disabled.
    /// </summary>
    public String? DisabledReason { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the command was disabled, if applicable.
    /// </summary>
    public DateTimeOffset? DisabledAt { get; set; }

    /// <summary>
    /// Gets or sets the configured scope policy for deploying this command.
    /// </summary>
    public CommandScopePolicy? ScopePolicy { get; set; } = CommandScopePolicy.Unspecified;

    /// <summary>
    /// Gets or sets the guild identifiers allowed when <see cref="ScopePolicy"/> is <see cref="CommandScopePolicy.Guild"/>.
    /// </summary>
    public List<UInt64> AllowedGuildIds { get; set; } = [];
}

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

/// <summary>
/// Builds canonical keys for storing and querying <see cref="CommandOverrideEntry"/> records.
/// </summary>
public static class CommandStateKey
{
    /// <summary>
    /// Builds the state key for a top-level command or slash group.
    /// </summary>
    /// <param name="commandMetadata">The command metadata identifying the assembly, type, and top-level name.</param>
    /// <returns>The canonical top-level command state key.</returns>
    public static String ForCommand(CommandMetadata commandMetadata) =>
        $"{commandMetadata.AssemblyName}:{commandMetadata.CommandType}:{commandMetadata.CommandName}";

    /// <summary>
    /// Builds the state key for a subcommand nested under a slash group.
    /// </summary>
    /// <param name="commandMetadata">The command metadata identifying the assembly, type, group, and subcommand name.</param>
    /// <returns>The canonical subcommand state key.</returns>
    public static String ForSubcommand(CommandMetadata commandMetadata) =>
        $"{commandMetadata.AssemblyName}:{commandMetadata.CommandType}:{commandMetadata.CommandName}:{commandMetadata.SubCommandName}";
}