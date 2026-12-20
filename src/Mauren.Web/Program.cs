using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.Interactions;
using Discord.LibDave;
using Discord.Rest;
using Discord.Webhook;
using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions;
using Mauren.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Routes = Mauren.Discord.UI.Routes;

namespace Mauren.Web;

/// <summary>
/// Application entry point.
/// </summary>
public class Program
{
    /// <summary>
    /// Builds, configures, and runs the web application host.
    /// </summary>
    /// <param name="args">Command-line arguments passed to the application.</param>
    /// <returns>A <see cref="Task"/> representing the lifetime of the running host.</returns>
    public static async Task Main(String[] args)
    {
        // Create an application builder
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        // Enable static web assets
        builder.WebHost.UseStaticWebAssets();

        // Configure the application's services
        builder.Services.ConfigureServices(builder.Configuration, builder.Environment);

        // Add the content directory
        builder.Services.AddContentFileProvider(builder.Environment);

        // Build the application host
        await using WebApplication host = builder.Build();

        // Configure the application's request processing pipeline
        host.Configure(builder.Environment);

        // Run the application host
        await host.RunAsync();
    }
}

/// <summary>
/// Extension methods for configuring services and the request pipeline on the application host.
/// </summary>
public static class ProgramExtensions
{
    /// <summary>
    /// Register application services in the provided <paramref name="services"/>.
    /// </summary>
    /// 
    /// <param name="services">
    /// The <see cref="IServiceCollection"/> to register services in.
    /// </param>
    /// 
    /// <param name="configuration">
    /// The application's <see cref="IConfiguration"/> provider.
    /// </param>
    ///
    /// <param name="environment">
    /// The optional <see cref="IHostEnvironment"/> used to configure environment-specific diagnostics.
    /// </param>
    public static void ConfigureServices(this IServiceCollection services, IConfigurationManager configuration, IHostEnvironment? environment = null)
    {
        // Add appsettings in Content folder
        configuration.AddJsonFile("Content/appsettings.json", optional: true, reloadOnChange: true);

        // Add Razor Components services
        services.AddRazorComponents()
            .AddInteractiveServerComponents(options =>
            {
                options.DetailedErrors = environment?.IsDevelopment() ?? false;
            });

        services.AddOpenIdConnectAuthentication(configuration);
        services.AddOpenIdConnectAuthorization(configuration);
        services.AddOpenIdConnectEnvironmentShim();
        services.AddCascadingAuthenticationState();
        services.AddCurrentUser<CurrentUser>();
        services.AddScoped<IRequestAuthorizer, RequestAuthorizer>();
        
        // Add Data Protection services
        services.AddDataProtection()
            .SetApplicationName("Mauren.Web");
        
        // Configure Key Management options
        services.AddOptions<KeyManagementOptions>()
            .Configure<IFileProvider, ILoggerFactory>((keyManagementOptions, fileProvider, loggerFactory) =>
            {
                // Get the root directory of the file provider
                String? rootDirectoryPath = fileProvider switch
                {
                    PhysicalFileProvider physicalFileProvider => physicalFileProvider.Root,
                    _ => fileProvider.GetFileInfo(String.Empty).PhysicalPath,
                };

                if (!String.IsNullOrWhiteSpace(rootDirectoryPath))
                {
                    String keysPath = Path.Combine(rootDirectoryPath, "DataProtection-Keys");
                    DirectoryInfo keysDirectory = Directory.CreateDirectory(keysPath);
                    keyManagementOptions.XmlRepository = new FileSystemXmlRepository(keysDirectory, loggerFactory);
                }
            });

        services.Configure<ForwardedHeadersOptions>(configuration.GetSection("ForwardedHeaders"));
        services.AddForwardedHeadersEnvironmentShim();

        // Add Discord application services
        services.AddDiscordApplicationServices();
        // Add Discord infrastructure services
        services.AddDiscordInfrastructureServices(configuration);

        // Add routing configuration
        services.Configure<Routing>(configuration.GetSection(nameof(Routing)));

        // Add Plugin loader
        services.AddPluginLoader<IInteractionModuleBase>(configuration, options =>
        {
            options
                .ConfigureAssemblySharing(sharing =>
                {
                    sharing.ShareCommonAbstractions();
                    sharing.ShareAssembly<IInteractionContext>();
                    sharing.ShareAssembly<IInteractionModuleBase>();
                    sharing.ShareAssembly<DiscordSocketClient>();
                    sharing.ShareAssembly<RestUserMessage>();
                    sharing.ShareAssembly<CommandService>();
                    sharing.ShareAssembly<DiscordWebhookClient>();
                    sharing.ShareAssembly<DaveDecryptor>();
                })
                .ForwardHostService<DiscordSocketClient>()
                .ForwardHostService<IDiscordClient>()
                .ForwardHostService<IFileProvider>()
                .UseShadowCopying();
        });
        // Add Plugin endpoints and Razor components
        services.AddPluginEndpoints<IInteractionModuleBase>();
        services.AddPluginRazorComponents<IInteractionModuleBase>();
        services.AddPluginBlazorCacheSynchronizer<IInteractionModuleBase>();
        // Add Plugin hosted service manager
        services.AddPluginHostedServices<IInteractionModuleBase>();
        // Add Plugin static assets
        services.AddPluginStaticAssets<IInteractionModuleBase>();
    }

    /// <summary>
    /// Configure the application request processing pipeline.
    /// </summary>
    /// 
    /// <param name="application">
    /// The application host.
    /// </param>
    /// 
    /// <param name="environment">
    /// The application's <see cref="IWebHostEnvironment"/>.
    /// </param>
    public static void Configure(this IApplicationBuilder application, IWebHostEnvironment environment)
    {
        // Get Configuration instance
        IConfiguration configuration = application.ApplicationServices.GetRequiredService<IConfiguration>();
        
        // If the current hosting environment is a development environment
        if (environment.IsDevelopment())
        {
            // Use the developer exception page
            application.UseDeveloperExceptionPage();
        }
        // Otherwise
        else
        {
            // Use the exception handler
            application.UseExceptionHandler("/Error");
            // Use HSTS
            application.UseHsts();
        }
        
        ForwardedHeadersOptions forwardedHeaders = application.ApplicationServices
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value;

        if (forwardedHeaders.ForwardedHeaders != ForwardedHeaders.None)
        {
            // Use Forwarded Headers
            application.UseForwardedHeaders();
        }
        else
        {
            // Use HTTPS Redirection
            application.UseHttpsRedirection();
        }

        // Use Routing
        application.UseRouting();

        // Use Authentication
        application.UseAuthentication();

        // Use Authorization
        application.UseAuthorization();

        // Set file upload limit for plugin upload UI
        application.Use((httpContext, next) =>
        {
            // If the method/path match the expected values
            if (HttpMethods.IsPost(httpContext.Request.Method) &&
                httpContext.Request.Path.Equals(Routes.Plugins.Upload, StringComparison.OrdinalIgnoreCase))
            {
                IHttpMaxRequestBodySizeFeature?
                    sizeFeature = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (sizeFeature is { IsReadOnly: false })
                {
                    // Set max request body size to 100MB
                    sizeFeature.MaxRequestBodySize = 100 * 1024 * 1024;
                }
            }

            return next(httpContext);
        });

        // Use Antiforgery
        application.UseAntiforgery();

        // Synchronize Blazor Server caches with plugin load/unload events
        application.UsePluginBlazorCacheSynchronizer<IInteractionModuleBase>();

        // Map Razor Pages
        application.UseEndpoints(builder =>
        {
            // Map static assets
            builder.MapStaticAssets();

            // OIDC login endpoint
            builder.MapMethods("/auth/login", ["GET", "POST"], (String? returnUrl) =>
            {
                Boolean isValidUrl = !String.IsNullOrWhiteSpace(returnUrl)
                                     && returnUrl.StartsWith('/')
                                     && !returnUrl.StartsWith("//")
                                     && !returnUrl.StartsWith("/\\");
                
                String redirectUri = isValidUrl ? returnUrl! : "/";
                AuthenticationProperties properties = new() { RedirectUri = redirectUri };
                IList<String> schemes =
                [
                    OpenIdConnectDefaults.AuthenticationScheme
                ];
                return Results.Challenge(properties, schemes);
            }).AllowAnonymous();

            // OIDC logout endpoint
            builder.MapMethods("/auth/logout", ["POST"], (String? returnUrl) =>
            {
                String redirectUri = "/";
                AuthenticationProperties properties = new() { RedirectUri = redirectUri };
                IList<String> schemes =
                [
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    OpenIdConnectDefaults.AuthenticationScheme,
                ];
                return Results.SignOut(properties, schemes);
            }).AllowAnonymous();

            // Map Plugin endpoints, Razor components, and static assets
            builder.MapPluginEndpoints<IInteractionModuleBase>();
            builder.MapPluginRazorComponents<IInteractionModuleBase, App>()
                .AddInteractiveServerRenderMode();
            builder.MapPluginStaticAssets<IInteractionModuleBase>();

            // Map Razor Components
            builder.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode()
                .AddDiscordUIComponents();
        });
    }
}

/// <summary>
/// Extension methods for registering <see cref="IFileProvider"/> services.
/// </summary>
public static class IFileProviderExtensions
{
    /// <summary>
    /// Registers a singleton <see cref="PhysicalFileProvider"/> rooted at the specified <paramref name="subpath"/> under the content root.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to register the file provider in.</param>
    /// <param name="environment">The hosting environment providing the content root path.</param>
    /// <param name="subpath">The relative subpath under the content root. Defaults to <c>Content</c>.</param>
    /// <returns>The provided <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AddContentFileProvider(this IServiceCollection services, IHostEnvironment environment, String subpath = "Content")
    {
        String contentPath = Path.Combine(environment.ContentRootPath, subpath);
        services.AddSingleton<IFileProvider>(new PhysicalFileProvider(contentPath));
        return services;
    }
}
