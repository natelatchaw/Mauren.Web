namespace Mauren.Discord.Application.Abstractions.Modules;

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
