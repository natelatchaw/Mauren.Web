using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Mauren.Web;

/// <summary>
/// Evaluates named authorization policies against the current Blazor/HTTP <see cref="AuthenticationState"/>.
/// </summary>
internal sealed class RequestAuthorizer : IRequestAuthorizer, IDisposable
{
    private readonly IAuthorizationService _authorizationService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;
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

    private void OnAuthenticationStateChanged(Task<AuthenticationState> task) =>
        _authenticationStateTask = task;
}
