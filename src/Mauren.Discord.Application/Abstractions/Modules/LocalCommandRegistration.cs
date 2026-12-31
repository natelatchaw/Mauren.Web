using System;
using System.Collections.Generic;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Describes a top-level Discord application command currently registered locally in the host's interaction service
/// along with its module and plugin tracking state.
/// </summary>
public sealed class LocalCommandRegistration : ICommandRegistration
{
    /// <inheritdoc/>
    public CommandType Type => Command.Type;

    /// <inheritdoc/>
    public String Name => Command.Name;

    /// <summary>
    /// Gets the command identity metadata.
    /// </summary>
    public required CommandMetadata Command { get; init; }

    /// <summary>
    /// Gets the Discord.Net module name declaring the command.
    /// </summary>
    public required String ModuleName { get; init; }

    /// <summary>
    /// Gets the host plugin identifier, or <see langword="null"/> if the module is untracked.
    /// </summary>
    public String? PluginId { get; init; }

    /// <summary>
    /// Gets a value indicating whether the owning module is tracked by the host module repository.
    /// </summary>
    public required Boolean IsTrackedByHost { get; init; }

    /// <summary>
    /// Gets the nested subcommands belonging to this slash group, if any.
    /// </summary>
    public IReadOnlyList<SlashSubCommandMetadata> SubCommands { get; init; } = [];
}
