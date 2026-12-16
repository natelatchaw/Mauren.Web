using Mauren.Discord.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System;
using System.Security.Claims;

namespace Mauren.Web
{
    /// <summary>
    /// Resolves the current user's identity and claims from the active <see cref="HttpContext"/>.
    /// </summary>
    public class CurrentUser : ICurrentUser
    {
        /// <summary>
        /// Accessor for the current <see cref="HttpContext"/>.
        /// </summary>
        private readonly IHttpContextAccessor _httpContextAccessor;

        /// <summary>
        /// Monitor for OpenID Connect claim mapping options.
        /// </summary>
        private readonly IOptionsMonitor<OpenIdConnectClaimMappings> _optionsMonitor;

        /// <summary>
        /// Initializes a new instance of the <see cref="CurrentUser"/> class.
        /// </summary>
        /// <param name="httpContextAccessor">The HTTP context accessor.</param>
        /// <param name="optionsMonitor">The OpenID Connect claim mappings options monitor.</param>
        public CurrentUser(IHttpContextAccessor httpContextAccessor, IOptionsMonitor<OpenIdConnectClaimMappings> optionsMonitor)
        {
            _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
            _optionsMonitor = optionsMonitor ?? throw new ArgumentNullException(nameof(optionsMonitor));
        }

        /// <inheritdoc/>
        Boolean ICurrentUser.IsAuthenticated => ClaimsPrincipal?.Identity?.IsAuthenticated ?? false;

        /// <inheritdoc/>
        String? ICurrentUser.UserId => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserIdClaimType);

        /// <inheritdoc/>
        String? ICurrentUser.UserName => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserNameClaimType);

        /// <inheritdoc/>
        String? ICurrentUser.Email => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.EmailClaimType);

        /// <summary>
        /// Gets the <see cref="System.Security.Claims.ClaimsPrincipal"/> associated with the current HTTP context, if any.
        /// </summary>
        private ClaimsPrincipal? ClaimsPrincipal => _httpContextAccessor.HttpContext switch
        {
            HttpContext httpContext => httpContext.User,
            null => null,
        };

        /// <inheritdoc/>
        Boolean ICurrentUser.IsInRole(String role) => ClaimsPrincipal?.IsInRole(role) ?? false;
    }
}
