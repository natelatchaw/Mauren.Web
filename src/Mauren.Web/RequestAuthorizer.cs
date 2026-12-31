using System.Threading.Tasks;
using System.Threading;
using System;
using Mauren.Discord.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Mauren.Web;

/// <summary>
/// Evaluates named authorization policies against the current Blazor/HTTP <see cref="AuthenticationState"/>.
/// </summary>
internal sealed class RequestAuthorizer : IRequestAuthorizer, IDisposable
{
    /// <summary>
    /// ASP.NET Core authorization service evaluating named policies.
    /// </summary>
    private readonly IAuthorizationService _authorizationService;

    /// <summary>
    /// Authentication state provider for the current Blazor circuit or HTTP request.
    /// </summary>
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    /// <summary>
    /// Cached authentication state task for the active Blazor circuit.
    /// </summary>
    private Task<AuthenticationState>? _authenticationStateTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestAuthorizer"/> class.
    /// </summary>
    /// <param name="authorizationService">The ASP.NET Core authorization service.</param>
    /// <param name="authenticationStateProvider">The authentication state provider for the current circuit or request.</param>
    public RequestAuthorizer(
        IAuthorizationService authorizationService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _authorizationService = authorizationService;
        _authenticationStateProvider = authenticationStateProvider;
        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    /// <inheritdoc/>
    async ValueTask<Boolean> IRequestAuthorizer.AuthorizeAsync(String policy, CancellationToken cancellationToken)
    {
        _authenticationStateTask ??= _authenticationStateProvider.GetAuthenticationStateAsync();
        AuthenticationState authenticationState = await _authenticationStateTask;
        AuthorizationResult result = await _authorizationService.AuthorizeAsync(authenticationState.User, policy);
        return result.Succeeded;
    }

    /// <inheritdoc/>
    public void Dispose() =>
        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;

    /// <summary>
    /// Updates the cached authentication state task when the Blazor circuit authentication state changes.
    /// </summary>
    /// <param name="task">The updated authentication state task.</param>
    private void OnAuthenticationStateChanged(Task<AuthenticationState> task) =>
        _authenticationStateTask = task;
}
