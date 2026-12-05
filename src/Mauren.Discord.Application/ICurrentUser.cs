using System;

namespace Mauren.Discord.Application
{
    public interface ICurrentUser
    {
        Boolean IsAuthenticated { get; }
        String? UserId { get; }
        String? UserName { get; }
        String? Email { get; }
        Boolean IsInRole(String role);
    }
}
