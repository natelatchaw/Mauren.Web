using System;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

[AuthorizePolicy(Policies.Administrator)]
/// <summary>
/// Command to resolve a cross-scope (Global + Guild) duplicate registration for a Discord command.
/// </summary>
/// <param name="Command">The metadata identifying the duplicated command.</param>
/// <param name="GuildId">The target Discord guild identifier.</param>
/// <param name="Action">The remediation action to perform.</param>
[AuthorizePolicy(Policies.Administrator)]
public record RemediateCommandScopeCommand (CommandMetadata Command, UInt64 GuildId, ScopeRemediationAction Action);

/// <summary>
/// Specifies how to resolve a command deployed both globally and to a guild.
/// </summary>
public enum ScopeRemediationAction
{
    /// <summary>
    /// Deploy to the guild first, then delete the global registration.
    /// </summary>
    MoveGlobalToGuild,

    /// <summary>
    /// Deploy globally first, then delete the guild registration.
    /// </summary>
    MoveGuildToGlobal,

    /// <summary>
    /// Delete the global registration while keeping the guild registration.
    /// </summary>
    RemoveGlobalKeepGuild,

    /// <summary>
    /// Delete the guild registration while keeping the global registration.
    /// </summary>
    RemoveGuildKeepGlobal,
}