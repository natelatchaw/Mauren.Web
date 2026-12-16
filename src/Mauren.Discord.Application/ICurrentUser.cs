using System;

namespace Mauren.Discord.Application
{
    /// <summary>
    /// Represents the currently authenticated user in the application context.
    /// </summary>
    public interface ICurrentUser
    {
        /// <summary>
        /// Gets a value indicating whether the current user is authenticated.
        /// </summary>
        Boolean IsAuthenticated { get; }

        /// <summary>
        /// Gets the unique identifier of the current user, if authenticated.
        /// </summary>
        String? UserId { get; }

        /// <summary>
        /// Gets the username of the current user, if authenticated.
        /// </summary>
        String? UserName { get; }

        /// <summary>
        /// Gets the email address of the current user, if authenticated.
        /// </summary>
        String? Email { get; }

        /// <summary>
        /// Determines whether the current user belongs to the specified role.
        /// </summary>
        /// <param name="role">The name of the role to check.</param>
        /// <returns><see langword="true"/> if the user is in the specified role; otherwise, <see langword="false"/>.</returns>
        Boolean IsInRole(String role);
    }
}
