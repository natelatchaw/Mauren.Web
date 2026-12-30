using System;
using System.IO;
using Mauren.Discord.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Mauren.Web;

/// <summary>
/// Extension methods for registering <see cref="IFileProvider"/> services.
/// </summary>
public static class IFileProviderExtensions
{
    /// <summary>
    /// Registers keyed singleton <see cref="PhysicalFileProvider"/> instances for the <c>config</c> and <c>media</c> directories
    /// and loads <c>appsettings.json</c> from the <c>config</c> provider.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register the file providers in.</param>
    /// <param name="configuration">The <see cref="IConfigurationManager"/> used to read storage path overrides and register <c>appsettings.json</c>.</param>
    /// <param name="environment">The hosting environment providing the content root path for local development defaults.</param>
    /// <returns>The provided <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddFileProviders(this IServiceCollection services, IConfigurationManager configuration,
        IHostEnvironment environment)
    {
        // Get the value of the DOTNET_RUNNING_IN_CONTAINER environment variable
        String? containerVariable = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER");
        // Determine if this application is running in a container
        Boolean isRunningInContainer = String.Equals(containerVariable, "true", StringComparison.OrdinalIgnoreCase);

        // Determine the path of the /config directory
        String configPath = Path.GetFullPath(configuration.GetValue<String>("Storage:ConfigPath") switch
        {
            { } configurationValue => configurationValue,
            _ => isRunningInContainer switch
            {
                true => "/config",
                false => Path.Combine(environment.ContentRootPath, "config")
            }
        });
        DirectoryInfo configDirectory = Directory.CreateDirectory(configPath);
        PhysicalFileProvider configFileProvider = new(configDirectory.FullName);
        services.AddKeyedSingleton<IFileProvider>(FileProviderKeys.Config, configFileProvider);
        configuration.AddJsonFile(configFileProvider, "appsettings.json", optional: true, reloadOnChange: true);
        
        // Determine the path of the /media directory
        String mediaPath = Path.GetFullPath(configuration.GetValue<String>("Storage:MediaPath") switch
        {
            { } configurationValue => configurationValue,
            _ => isRunningInContainer switch
            {
                true => "/media",
                false => Path.Combine(environment.ContentRootPath, "media")
            }
        });
        DirectoryInfo mediaDirectory = Directory.CreateDirectory(mediaPath);
        PhysicalFileProvider mediaFileProvider = new(mediaDirectory.FullName);
        services.AddKeyedSingleton<IFileProvider>(FileProviderKeys.Media, mediaFileProvider);

        return services;
    }
}
