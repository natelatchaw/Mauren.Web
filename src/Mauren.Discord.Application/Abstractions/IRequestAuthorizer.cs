using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Application.Abstractions;

/// <summary>
/// Evaluates whether the current execution context satisfies a named authorization policy.
/// </summary>
public interface IRequestAuthorizer
{
    /// <summary>
    /// Determines whether the current user satisfies <paramref name="policy"/>.
    /// </summary>
    ValueTask<Boolean> AuthorizeAsync(String policy, CancellationToken cancellationToken = default);
}