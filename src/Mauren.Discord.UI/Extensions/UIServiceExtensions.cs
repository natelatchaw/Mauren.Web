using Microsoft.AspNetCore.Builder;
using System.Reflection;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class UIServiceExtensions
    {
        /// <summary>
        /// Gets the <see cref="Assembly"/> containing the Discord UI Razor components.
        /// </summary>
        public static Assembly ComponentAssembly => typeof(UIServiceExtensions).Assembly;

        /// <summary>
        /// Registers the Discord UI Razor component assembly with the host's Razor Components endpoints.
        /// </summary>
        public static RazorComponentsEndpointConventionBuilder AddDiscordUIComponents(
            this RazorComponentsEndpointConventionBuilder builder)
        {
            return builder.AddAdditionalAssemblies(ComponentAssembly);
        }
    }
}
