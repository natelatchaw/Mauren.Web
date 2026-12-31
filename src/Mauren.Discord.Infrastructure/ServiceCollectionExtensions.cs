using System;
using Discord.Commands;
using Discord.Interactions;
using Discord.Net;
using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Features.Configuration;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.DependencyInjection;
using Mauren.Discord.Infrastructure.Modules;
using Mauren.Discord.Infrastructure.Plugins;
using Mauren.Discord.Infrastructure;
using Microsoft.Extensions.Configuration;
using RunMode = Discord.Interactions.RunMode;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for setting up Discord core services in an <see cref="IServiceCollection"/>.
/// </summary>
public static class DiscordCoreServiceCollectionExtensions
{
    /// <summary>
    /// Adds Discord infrastructure services and options configuration to the specified <see cref="IServiceCollection"/>.
    /// </summary>
    ///
    /// <param name="services">
    /// The <see cref="IServiceCollection"/> to add services to.
    /// </param>
    ///
    /// <param name="configuration">
    /// The <see cref="IConfigurationManager"/> used to register configuration sources and bind options.
    /// </param>
    ///
    /// <returns>
    /// The same <see cref="IServiceCollection"/> instance so that additional calls can be chained.
    /// </returns>
    public static IServiceCollection AddDiscordInfrastructureServices(this IServiceCollection services, IConfigurationManager configuration)
    {
        // Add the options provider service for bot options
        services.AddOptionsProvider<BotOptions>(configuration, "data.json");

        // Add the options provider service for command management
        services.AddOptionsProvider<CommandManagementOptions>(configuration, "commands.json");
        // Add the command state store service
        services.AddSingleton<ICommandStateStore, CommandStateStore>();

        // Add the manifest parser
        services.AddSingleton<IManifestParser, JsonManifestParser>();
        // Add the bot worker
        services.AddBotWorker();
        // Add the plugin worker
        services.AddPluginWorker<IInteractionModuleBase>();

        // Add Discord.Net services
        services.AddDiscordNet(configuration, new DiscordNetConfig
        {
            // Configure the Discord Socket
            DiscordSocketConfig = new DiscordSocketConfig
            {
                EnableVoiceDaveEncryption = true,
            },
            // Configure the Command Service
            CommandServiceConfig = new CommandServiceConfig
            {

            },
            // Configure the Interaction Service
            InteractionServiceConfig = new InteractionServiceConfig
            {
                DefaultRunMode = RunMode.Async,
            },
        });
        // Add Logging Binder service
        services.AddHostedService<LoggingBinderService>();

        // Add Connection Status Tracker service
        services.AddSingleton<ConnectionStatusTracker>();
        services.AddSingleton<IConnectionStatusProvider>((IServiceProvider serviceProvider) => serviceProvider.GetRequiredService<ConnectionStatusTracker>());
        services.AddHostedService((IServiceProvider serviceProvider) => serviceProvider.GetRequiredService<ConnectionStatusTracker>());

        // Return the service collection
        return services;
    }
}
