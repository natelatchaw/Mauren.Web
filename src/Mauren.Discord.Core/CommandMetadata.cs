using System;
using System.Collections.Generic;

namespace Mauren.Discord.Core;

/// <summary>
/// Represents the top-level Discord application command category.
/// </summary>
public enum CommandType
{
    /// <summary>
    /// A slash command or slash command group.
    /// </summary>
    Slash,

    /// <summary>
    /// A user context-menu command.
    /// </summary>
    User,

    /// <summary>
    /// A message context-menu command.
    /// </summary>
    Message,
}

/// <summary>
/// Describes a top-level Discord application command currently registered in the interaction service.
/// </summary>
public sealed class LoadedCommandMetadata
{
    /// <summary>
    /// Gets the top-level command or group name.
    /// </summary>
    public required String Name { get; init; }

    /// <summary>
    /// Gets the Discord application command type.
    /// </summary>
    public required CommandType CommandType { get; init; }

    /// <summary>
    /// Gets the slash group name when the command represents a <c>[Group]</c> module.
    /// </summary>
    public String? GroupName { get; init; }

    /// <summary>
    /// Gets the Discord.Net module name declaring the command.
    /// </summary>
    public required String ModuleName { get; init; }

    /// <summary>
    /// Gets the simple name of the assembly containing the command module.
    /// </summary>
    public required String AssemblyName { get; init; }

    /// <summary>
    /// Gets the host plugin identifier, or <see langword="null"/> if the module is untracked.
    /// </summary>
    public String? PluginId { get; init; }

    /// <summary>
    /// Gets a value indicating whether the owning module is tracked by the host module repository.
    /// </summary>
    public required Boolean IsTrackedByHost { get; init; }
}

/// <summary>
/// Represents a duplicate top-level command collision detected prior to Discord REST synchronization.
/// </summary>
public sealed class CommandConflict
{
    /// <summary>
    /// Gets the conflicting top-level command name.
    /// </summary>
    public required String CommandName { get; init; }

    /// <summary>
    /// Gets the conflicting Discord application command type.
    /// </summary>
    public required CommandType CommandType { get; init; }

    /// <summary>
    /// Gets all loaded command entries participating in the conflict.
    /// </summary>
    public required IReadOnlyList<LoadedCommandMetadata> Sources { get; init; }
}
