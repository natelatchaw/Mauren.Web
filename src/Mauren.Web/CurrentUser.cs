using System.Security.Claims;
using System.Threading.Tasks;
using System;
using Mauren.Discord.Application;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Mauren.Web;

/// <summary>
/// Resolves the current user's identity and claims from the active <see cref="HttpContext"/>.
/// </summary>
public class CurrentUser : ICurrentUser, IDisposable
{
    /// <summary>
    /// Accessor for the current <see cref="HttpContext"/>.
    /// </summary>
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Blazor authentication state provider used when <see cref="HttpContext"/> is unavailable.
    /// </summary>
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    /// <summary>
    /// Monitor for OpenID Connect claim mapping options.
    /// </summary>
    private readonly IOptionsMonitor<OpenIdConnectClaimMappings> _optionsMonitor;

    /// <summary>
    /// Cached authentication state task for the active Blazor circuit.
    /// </summary>
    private Task<AuthenticationState>? _authenticationStateTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="CurrentUser"/> class.
    /// </summary>
    /// <param name="httpContextAccessor">The HTTP context accessor.</param>
    /// <param name="authenticationStateProvider">The authentication state provider.</param>
    /// <param name="optionsMonitor">The OpenID Connect claim mappings options monitor.</param>
    public CurrentUser(IHttpContextAccessor httpContextAccessor,
        AuthenticationStateProvider authenticationStateProvider,
        IOptionsMonitor<OpenIdConnectClaimMappings> optionsMonitor)
    {
        ArgumentNullException.ThrowIfNull(httpContextAccessor);
        ArgumentNullException.ThrowIfNull(authenticationStateProvider);
        ArgumentNullException.ThrowIfNull(optionsMonitor);

        _httpContextAccessor = httpContextAccessor;
        _authenticationStateProvider = authenticationStateProvider;
        _optionsMonitor = optionsMonitor;

        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    /// <summary>
    /// Gets the <see cref="System.Security.Claims.ClaimsPrincipal"/> associated with the current HTTP context or circuit, if any.
    /// </summary>
    private ClaimsPrincipal? ClaimsPrincipal
    {
        get
        {
            if (_httpContextAccessor.HttpContext is { } httpContext)
            {
                return httpContext.User;
            }

            _authenticationStateTask ??= _authenticationStateProvider.GetAuthenticationStateAsync();

            if (_authenticationStateTask.IsCompletedSuccessfully)
            {
                return _authenticationStateTask.Result.User;
            }

            return null;
        }
    }

    /// <inheritdoc/>
    Boolean ICurrentUser.IsAuthenticated => ClaimsPrincipal?.Identity?.IsAuthenticated ?? false;

    /// <inheritdoc/>
    String? ICurrentUser.UserId => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserIdClaimType);

    /// <inheritdoc/>
    String? ICurrentUser.UserName => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserNameClaimType);

    /// <inheritdoc/>
    String? ICurrentUser.Email => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.EmailClaimType);

    /// <inheritdoc/>
    Boolean ICurrentUser.IsInRole(String role) => ClaimsPrincipal?.IsInRole(role) ?? false;

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
    }

    /// <summary>
    /// Updates the cached authentication state task when the Blazor circuit authentication state changes.
    /// </summary>
    /// <param name="task">The updated authentication state task.</param>
    private void OnAuthenticationStateChanged(Task<AuthenticationState> task)
    {
        _authenticationStateTask = task;
    }
}
