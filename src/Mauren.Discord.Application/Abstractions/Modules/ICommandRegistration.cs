using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Represents a Discord application command registration (local or remote) keyed by <see cref="Type"/> and <see cref="Name"/>.
/// </summary>
public interface ICommandRegistration
{
    /// <summary>
    /// Gets the Discord application command category.
    /// </summary>
    public abstract CommandType Type { get; }

    /// <summary>
    /// Gets the top-level command name.
    /// </summary>
    public abstract String Name { get; }

    /// <summary>
    /// Gets the case-insensitive <see cref="CommandKey"/> for this registration.
    /// </summary>
    public CommandKey Key => new(Type, Name);
}