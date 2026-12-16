using System;

namespace Mauren.Discord.Application
{
    /// <summary>
    /// Defines authorization policy name constants used across the application.
    /// </summary>
    public static class Policies
    {
        /// <summary>
        /// The policy name requiring administrator privileges.
        /// </summary>
        public const String Administrator = nameof(Administrator);

        /// <summary>
        /// The policy name requiring standard user privileges.
        /// </summary>
        public const String User = nameof(User);
    }
}
