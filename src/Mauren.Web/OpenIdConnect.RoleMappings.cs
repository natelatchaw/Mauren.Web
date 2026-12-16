using System;
using System.Collections;
using System.Collections.Generic;

namespace Mauren.Web
{
    /// <summary>
    /// Configures OpenID Connect role names mapped to application authorization policies.
    /// </summary>
    public class OpenIdConnectRoleMappings
    {
        /// <summary>
        /// Gets or sets the role names granted administrator access.
        /// </summary>
        public IEnumerable<String> Administrator { get; set; } = Array.Empty<String>();

        /// <summary>
        /// Gets or sets the role names granted standard user access.
        /// </summary>
        public IEnumerable<String> User { get; set; } = Array.Empty<String>();
    }
}