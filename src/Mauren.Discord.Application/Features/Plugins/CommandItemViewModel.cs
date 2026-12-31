using System;
using System.Collections.Generic;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// View model correlating a locally loaded command registration with its local override and remote Discord state.
/// </summary>
public sealed class CommandItemViewModel
{
    /// <summary>
    /// Gets the local command registration from the host's interaction service.
    /// </summary>
    public required LocalCommandRegistration Registration { get; init; }

    /// <summary>
    /// Gets a value indicating whether the command is disabled locally in <c>commands.json</c>.
    /// </summary>
    public required Boolean IsDisabledLocally { get; init; }

    /// <summary>
    /// Gets the optional administrative reason why the command was disabled locally.
    /// </summary>
    public String? DisabledReason { get; init; }

    /// <summary>
    /// Gets the matching global Discord REST command registration, if deployed globally.
    /// </summary>
    public RemoteCommandRegistration? GlobalRemoteRegistration { get; init; }

    /// <summary>
    /// Gets the matching guild Discord REST command registration, if deployed to the selected guild.
    /// </summary>
    public RemoteCommandRegistration? GuildRemoteRegistration { get; init; }

    /// <summary>
    /// Gets a value indicating whether the command is deployed both globally and to the selected guild.
    /// </summary>
    public Boolean HasCrossScopeDuplicate => GlobalRemoteRegistration is not null &&
                                             GuildRemoteRegistration is not null;

    /// <summary>
    /// Gets the nested subcommands belonging to this slash group, if any.
    /// </summary>
    public IReadOnlyList<SubCommandItemViewModel> SubCommands { get; init; } = [];
}