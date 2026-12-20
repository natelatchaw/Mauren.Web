using System;
using Mauren.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Authorization;

public sealed class ForwardedHeadersEnvironmentShimTests
{
    private const String EnvVarName = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";

    [Fact]
    public void AddForwardedHeadersEnvironmentShim_EnablesHeadersAndClearsNetworksWhenTrue()
    {
        String? original = Environment.GetEnvironmentVariable(EnvVarName);
        try
        {
            Environment.SetEnvironmentVariable(EnvVarName, "true");

            ServiceCollection services = new();
            services.AddForwardedHeadersEnvironmentShim();

            using ServiceProvider provider = services.BuildServiceProvider();
            ForwardedHeadersOptions options = provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

            Assert.Equal(
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
                options.ForwardedHeaders);
            Assert.Empty(options.KnownIPNetworks);
            Assert.Empty(options.KnownProxies);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvVarName, original);
        }
    }

    [Fact]
    public void AddForwardedHeadersEnvironmentShim_DisablesHeadersWhenFalse()
    {
        String? original = Environment.GetEnvironmentVariable(EnvVarName);
        try
        {
            Environment.SetEnvironmentVariable(EnvVarName, "false");

            ServiceCollection services = new();
            services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor);
            services.AddForwardedHeadersEnvironmentShim();

            using ServiceProvider provider = services.BuildServiceProvider();
            ForwardedHeadersOptions options = provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

            Assert.Equal(ForwardedHeaders.None, options.ForwardedHeaders);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvVarName, original);
        }
    }
}
