using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using Mauren.Discord.Core;

namespace Mauren.Discord.Application.Abstractions.Modules;

/// <summary>
/// Inspects loaded Discord interaction modules and validates top-level command registrations prior to REST synchronization.
/// </summary>
public interface IModuleValidator
{
    /// <summary>
    /// Retrieves local registrations for all top-level Discord application commands currently loaded in the interaction service.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A read-only list of local command registrations.</returns>
    Task<IReadOnlyList<LocalCommandRegistration>> GetLoadedCommandsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates all loaded top-level commands for duplicate <c>(CommandType, Name)</c> collisions prior to Discord REST sync.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A read-only list of detected command conflicts.</returns>
    Task<IReadOnlyList<CommandConflict>> ValidateCommandsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies client login state, logs untracked modules, and throws if duplicate top-level commands exist.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A completed <see cref="Task"/> if validation passes; otherwise, a faulted <see cref="Task"/>.</returns>
    Task ValidateBeforeSyncAsync(CancellationToken cancellationToken = default);
}
