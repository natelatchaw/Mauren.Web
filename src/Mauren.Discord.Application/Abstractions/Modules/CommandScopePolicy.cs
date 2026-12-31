namespace Mauren.Discord.Application.Abstractions.Modules;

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
