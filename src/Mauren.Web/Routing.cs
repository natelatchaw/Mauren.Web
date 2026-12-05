using Microsoft.Extensions.Configuration;
using System;

namespace Mauren.Web
{
    public class Routing
    {
        [ConfigurationKeyName("DefaultPath")]
        public String? DefaultPath { get; set; }
    }
}
