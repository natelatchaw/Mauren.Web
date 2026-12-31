using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Builds canonical keys for storing and querying <see cref="CommandOverrideEntry"/> records.
/// </summary>
public static class CommandStateKey
{
    /// <summary>
    /// Builds the canonical state key for the specified <paramref name="commandMetadata"/>.
    /// </summary>
    /// <param name="commandMetadata">The command, group, or subcommand metadata.</param>
    /// <returns>The canonical state key used in <see cref="CommandManagementOptions.Commands"/>.</returns>
    public static String For(CommandMetadata commandMetadata) => commandMetadata switch
    {
        SlashSubCommandMetadata subCommandMetadata =>
            $"{subCommandMetadata.AssemblyName}|{subCommandMetadata.Type}|{subCommandMetadata.GroupName}|{subCommandMetadata.Name}",

        _ => $"{commandMetadata.AssemblyName}|{commandMetadata.Type}|{commandMetadata.Name}"
    };
}
