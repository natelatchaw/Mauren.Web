using Mauren.Discord.Application;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Extensions;
using Mauren.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Authorization;

public sealed class AuthorizationAndDispatcherTests
{
    [Fact]
    public async Task AddOpenIdConnectAuthorization_RegistersFailClosedPoliciesWhenRoleMappingsAreEmpty()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<String, String?>())
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        services.AddRouting();
        services.AddOpenIdConnectAuthorization(configuration);

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = false,
        });

        using IServiceScope scope = provider.CreateScope();
        IAuthorizationPolicyProvider policyProvider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        IAuthorizationService authorizationService = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        AuthorizationPolicy? adminPolicy = await policyProvider.GetPolicyAsync(Policies.Administrator);
        AuthorizationPolicy? userPolicy = await policyProvider.GetPolicyAsync(Policies.User);

        Assert.NotNull(adminPolicy);
        Assert.NotNull(userPolicy);

        ClaimsPrincipal authenticatedUser = new(new ClaimsIdentity([new Claim("sub", "user-1")], "Cookies"));

        Assert.False((await authorizationService.AuthorizeAsync(authenticatedUser, Policies.Administrator)).Succeeded);
        Assert.False((await authorizationService.AuthorizeAsync(authenticatedUser, Policies.User)).Succeeded);
    }

    [Fact]
    public async Task AddOpenIdConnectAuthorization_GrantsUserPolicyToAdministrators()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<String, String?>
            {
                [$"{OpenIdConnectAuthorizationConfigurationSections.RoleMappings}:Administrator:0"] = "mauren-admins",
                [$"{OpenIdConnectAuthorizationConfigurationSections.RoleMappings}:User:0"] = "mauren-users",
            })
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        services.AddRouting();
        services.AddOpenIdConnectAuthorization(configuration);

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = false,
        });

        using IServiceScope scope = provider.CreateScope();
        IAuthorizationService authorizationService = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        ClaimsPrincipal adminPrincipal = new(new ClaimsIdentity(
            [new Claim(ClaimsIdentity.DefaultRoleClaimType, "mauren-admins")],
            "Cookies"));

        ClaimsPrincipal userPrincipal = new(new ClaimsIdentity(
            [new Claim(ClaimsIdentity.DefaultRoleClaimType, "mauren-users")],
            "Cookies"));

        Assert.True((await authorizationService.AuthorizeAsync(adminPrincipal, Policies.Administrator)).Succeeded);
        Assert.True((await authorizationService.AuthorizeAsync(adminPrincipal, Policies.User)).Succeeded);
        Assert.False((await authorizationService.AuthorizeAsync(userPrincipal, Policies.Administrator)).Succeeded);
        Assert.True((await authorizationService.AuthorizeAsync(userPrincipal, Policies.User)).Succeeded);
    }

    [Fact]
    public void NormalizeRoleClaims_ExpandsJsonArrayAndUserInfoClaims()
    {
        const String roleClaimType = "groups";
        ClaimsIdentity identity = new(
            [new Claim(roleClaimType, "[\"alpha\",\"beta\"]", JsonClaimValueTypes.JsonArray)],
            "Cookies",
            "name",
            roleClaimType);

        using JsonDocument userInfo = JsonDocument.Parse("""{"groups":["beta","gamma"]}""");

        Mauren.Web.DependencyInjection.NormalizeRoleClaims(identity, roleClaimType, userInfo.RootElement);

        ClaimsPrincipal principal = new(identity);
        Assert.True(principal.IsInRole("alpha"));
        Assert.True(principal.IsInRole("beta"));
        Assert.True(principal.IsInRole("gamma"));
        Assert.Equal(3, identity.FindAll(roleClaimType).Count());
    }

    [Fact]
    public void NormalizeRoleClaims_HandlesSingleStringUserInfoClaim()
    {
        const String roleClaimType = "groups";
        ClaimsIdentity identity = new([], "Cookies", "name", roleClaimType);

        using JsonDocument userInfo = JsonDocument.Parse("""{"groups":"mauren-admins"}""");

        Mauren.Web.DependencyInjection.NormalizeRoleClaims(identity, roleClaimType, userInfo.RootElement);

        ClaimsPrincipal principal = new(identity);
        Assert.True(principal.IsInRole("mauren-admins"));
    }

    [Fact]
    public async Task AddCQRSPipeline_RegistersScopedDispatcherThatResolvesScopedDependencies()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<ScopedTestDependency>();
        services.AddTransient<ICommandHandler<TestScopedCommand, Result>, TestScopedCommandHandler>();

        ServiceDescriptor? dispatcherDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IDispatcher));
        Assert.NotNull(dispatcherDescriptor);
        Assert.Equal(ServiceLifetime.Scoped, dispatcherDescriptor.Lifetime);

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = false,
        });

        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
        Result result = await dispatcher.DispatchAsync(new TestScopedCommand());

        Assert.True(result.IsSuccess);
    }

    private sealed class ScopedTestDependency
    {
        public Guid InstanceId { get; } = Guid.NewGuid();
    }

    private sealed record TestScopedCommand;

    private sealed class TestScopedCommandHandler(ScopedTestDependency dependency) : ICommandHandler<TestScopedCommand, Result>
    {
        public ValueTask<Result> HandleAsync(TestScopedCommand command, CancellationToken cancellationToken = default)
        {
            Assert.NotEqual(Guid.Empty, dependency.InstanceId);
            return ValueTask.FromResult(Result.Success());
        }
    }
}
