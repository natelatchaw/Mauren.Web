using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Base discriminated record identifying a loaded Discord command, slash group, or subcommand within a plugin assembly.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the command.</param>
/// <param name="Name">The command, slash group, or subcommand name.</param>
public abstract record CommandMetadata(String AssemblyName, String Name)
{
    /// <summary>
    /// Gets the Discord application command category for this metadata entry.
    /// </summary>
    public abstract CommandType Type { get; }
}

/// <summary>
/// Identifies a standalone top-level Discord slash command.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the command.</param>
/// <param name="Name">The slash command name.</param>
public sealed record SlashCommandMetadata(String AssemblyName, String Name)
    : CommandMetadata(AssemblyName, Name)
{
    /// <inheritdoc/>
    public override CommandType Type => CommandType.Slash;
}

/// <summary>
/// Identifies a top-level Discord slash command group (<c>[Group]</c> module).
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the group.</param>
/// <param name="Name">The slash group name.</param>
public sealed record SlashGroupMetadata(String AssemblyName, String Name)
    : CommandMetadata(AssemblyName, Name)
{
    /// <inheritdoc/>
    public override CommandType Type => CommandType.Slash;
}

/// <summary>
/// Identifies a slash subcommand nested under a <see cref="SlashGroupMetadata"/> group.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the subcommand.</param>
/// <param name="GroupName">The parent slash group name.</param>
/// <param name="Name">The subcommand name.</param>
public sealed record SlashSubCommandMetadata(String AssemblyName, String GroupName, String Name)
    : CommandMetadata(AssemblyName, Name)
{
    /// <inheritdoc/>
    public override CommandType Type => CommandType.Slash;

    /// <summary>
    /// Gets the parent <see cref="SlashGroupMetadata"/> that owns this subcommand.
    /// </summary>
    public SlashGroupMetadata ParentGroup => new(AssemblyName, GroupName);
}

/// <summary>
/// Identifies a top-level Discord user context-menu command.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the command.</param>
/// <param name="Name">The user context-menu command name.</param>
public sealed record UserCommandMetadata(String AssemblyName, String Name)
    : CommandMetadata(AssemblyName, Name)
{
    /// <inheritdoc/>
    public override CommandType Type => CommandType.User;
}

/// <summary>
/// Identifies a top-level Discord message context-menu command.
/// </summary>
/// <param name="AssemblyName">The simple name of the assembly declaring the command.</param>
/// <param name="Name">The message context-menu command name.</param>
public sealed record MessageCommandMetadata(String AssemblyName, String Name)
    : CommandMetadata(AssemblyName, Name)
{
    /// <inheritdoc/>
    public override CommandType Type => CommandType.Message;
}
