using System.Collections.Generic;
using System;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Represents a duplicate top-level command collision detected prior to Discord REST synchronization.
/// </summary>
public sealed class CommandConflict
{
    /// <summary>
    /// Gets the conflicting top-level command name.
    /// </summary>
    public required String CommandName { get; init; }

    /// <summary>
    /// Gets the conflicting Discord application command type.
    /// </summary>
    public required CommandType CommandType { get; init; }

    /// <summary>
    /// Gets all local command registrations participating in the conflict.
    /// </summary>
    public required IReadOnlyList<LocalCommandRegistration> Sources { get; init; }
}
