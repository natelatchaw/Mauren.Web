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
internal sealed class RequestAuthorizer : IRequestAuthorizer
{
    private readonly IAuthorizationService _authorizationService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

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
    }

    /// <inheritdoc/>
    async ValueTask<Boolean> IRequestAuthorizer.AuthorizeAsync(String policy, CancellationToken cancellationToken)
    {
        AuthenticationState authenticationState = await _authenticationStateProvider.GetAuthenticationStateAsync();
        AuthorizationResult result = await _authorizationService.AuthorizeAsync(authenticationState.User, policy);
        return result.Succeeded;
    }
}