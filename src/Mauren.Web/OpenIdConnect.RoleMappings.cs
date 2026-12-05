using System;
using System.Collections;
using System.Collections.Generic;

namespace Mauren.Web
{
    public class OpenIdConnectRoleMappings
    {
        public IEnumerable<String> Administrator { get; set; } = Array.Empty<String>();
        public IEnumerable<String> User { get; set; } = Array.Empty<String>();
    }
}