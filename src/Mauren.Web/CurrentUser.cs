using Mauren.Discord.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System;
using System.Security.Claims;

namespace Mauren.Web
{
    public class CurrentUser : ICurrentUser
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IOptionsMonitor<OpenIdConnectClaimMappings> _optionsMonitor;
        private ClaimsPrincipal? ClaimsPrincipal => _httpContextAccessor.HttpContext switch
        {
            HttpContext httpContext => httpContext.User,
            null => null,
        };

        public CurrentUser(IHttpContextAccessor httpContextAccessor, IOptionsMonitor<OpenIdConnectClaimMappings> optionsMonitor)
        {
            _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
            _optionsMonitor = optionsMonitor ?? throw new ArgumentNullException(nameof(optionsMonitor));
        }

        Boolean ICurrentUser.IsAuthenticated => ClaimsPrincipal?.Identity?.IsAuthenticated ?? false;
        String? ICurrentUser.UserId => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserIdClaimType);
        String? ICurrentUser.UserName => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.UserNameClaimType);
        String? ICurrentUser.Email => ClaimsPrincipal?.FindFirstValue(_optionsMonitor.CurrentValue.EmailClaimType);
        Boolean ICurrentUser.IsInRole(String role) => ClaimsPrincipal?.IsInRole(role) ?? false;
    }
}
