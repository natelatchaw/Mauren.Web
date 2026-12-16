using Mauren.Discord.Infrastructure.Interactions;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// Extension methods for setting up interaction handler services.
    /// </summary>
    internal static class InteractionHandlerServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the interaction handler, command error handler, and its configuration options.
        /// </summary>
        /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
        /// <param name="configuration">The application configuration manager.</param>
        /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
        public static IServiceCollection AddInteractionHandler(this IServiceCollection services, IConfigurationManager configuration)
        {
            services.Configure<InteractionCommandErrorHandlerOptions>(configuration.GetSection("InteractionCommandErrorHandler"));
            services.AddTransient<IInteractionCommandErrorHandler, InteractionCommandErrorHandler>();
            services.AddHostedService<InteractionHandler>();

            return services;
        }
    }
}
