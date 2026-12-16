using Microsoft.Extensions.Configuration;
using System;

namespace Mauren.Web
{
    /// <summary>
    /// Configures application routing behavior.
    /// </summary>
    public class Routing
    {
        /// <summary>
        /// Gets or sets the default path to redirect root requests to.
        /// </summary>
        [ConfigurationKeyName("DefaultPath")]
        public String? DefaultPath { get; set; }
    }
}
