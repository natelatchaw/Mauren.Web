using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Case-insensitive composite key identifying a Discord application command by <see cref="Type"/> and <see cref="Name"/>.
/// </summary>
/// <param name="Type">The Discord application command category.</param>
/// <param name="Name">The top-level command name.</param>
public readonly record struct CommandKey(CommandType Type, String Name)
{
    /// <summary>
    /// Determines whether this key equals another nullable <see cref="CommandKey"/> using case-insensitive name comparison.
    /// </summary>
    /// <param name="other">The other key to compare against.</param>
    /// <returns><see langword="true"/> if both keys match; otherwise, <see langword="false"/>.</returns>
    public Boolean Equals(CommandKey? other) =>
        other.HasValue &&
        Type == other?.Type &&
        String.Equals(Name, other.Value.Name, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override Int32 GetHashCode() =>
        HashCode.Combine(Type, StringComparer.OrdinalIgnoreCase.GetHashCode(Name));
}