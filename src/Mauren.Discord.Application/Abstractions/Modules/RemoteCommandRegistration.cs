using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Describes an application command currently registered on Discord's REST API.
/// </summary>
public sealed class RemoteCommandRegistration : ICommandRegistration
{
    /// <summary>
    /// Gets the Discord Snowflake identifier of the remote command.
    /// </summary>
    public required UInt64 Id { get; init; }

    /// <inheritdoc/>
    public required String Name { get; init; }

    /// <inheritdoc/>
    public required CommandType Type { get; init; }

    /// <summary>
    /// Gets the Discord guild identifier for guild-scoped commands, or <see langword="null"/> for global commands.
    /// </summary>
    public UInt64? GuildId { get; init; }

    /// <summary>
    /// Gets a value indicating whether the remote command is registered globally.
    /// </summary>
    public Boolean IsGlobal => !GuildId.HasValue;
}
