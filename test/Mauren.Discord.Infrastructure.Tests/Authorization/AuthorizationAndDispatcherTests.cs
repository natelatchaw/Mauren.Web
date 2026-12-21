using Mauren.Discord.Application;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Validation;
using Mauren.Discord.Application.Extensions;
using Mauren.Web;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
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
        services.AddScoped<IRequestAuthorizer>(_ => new FakeRequestAuthorizer(_ => true));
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

    [Fact]
    public async Task AuthorizationPipelineBehavior_SkipsAuthorizerWhenRequestHasNoAuthorizePolicyAttribute()
    {
        FakeRequestAuthorizer authorizer = new(_ => false);
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<IRequestAuthorizer>(_ => authorizer);
        services.AddScoped<ScopedTestDependency>();
        services.AddTransient<ICommandHandler<TestScopedCommand, Result>, TestScopedCommandHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        Result result = await dispatcher.DispatchAsync(new TestScopedCommand());

        Assert.True(result.IsSuccess);
        Assert.Empty(authorizer.RequestedPolicies);
    }

    [Fact]
    public async Task AuthorizationPipelineBehavior_BlocksUnauthorizedCommandWithoutInvokingHandler()
    {
        FakeRequestAuthorizer authorizer = new(_ => false);
        InvocationCounter counter = new();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<IRequestAuthorizer>(_ => authorizer);
        services.AddSingleton(counter);
        services.AddTransient<ICommandHandler<ProtectedCommand, Result>, ProtectedCommandHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        Result result = await dispatcher.DispatchAsync(new ProtectedCommand());

        Assert.False(result.IsSuccess);
        Assert.Equal([Policies.Administrator], authorizer.RequestedPolicies);
        Assert.Equal(0, counter.Count);
    }

    [Fact]
    public async Task AuthorizationPipelineBehavior_BlocksUnauthorizedQueryReturningTypedResult()
    {
        FakeRequestAuthorizer authorizer = new(_ => false);
        InvocationCounter counter = new();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<IRequestAuthorizer>(_ => authorizer);
        services.AddSingleton(counter);
        services.AddTransient<IQueryHandler<ProtectedQuery, Result<String>>, ProtectedQueryHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        Result<String> result = await dispatcher.DispatchAsync<ProtectedQuery, String>(new ProtectedQuery());

        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal([Policies.Administrator], authorizer.RequestedPolicies);
        Assert.Equal(0, counter.Count);
    }

    [Fact]
    public async Task AuthorizationPipelineBehavior_AllowsAuthorizedRequestToReachHandler()
    {
        FakeRequestAuthorizer authorizer = new(policy => policy == Policies.Administrator);
        InvocationCounter counter = new();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<IRequestAuthorizer>(_ => authorizer);
        services.AddSingleton(counter);
        services.AddTransient<ICommandHandler<ProtectedCommand, Result>, ProtectedCommandHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        Result result = await dispatcher.DispatchAsync(new ProtectedCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal([Policies.Administrator], authorizer.RequestedPolicies);
        Assert.Equal(1, counter.Count);
    }

    [Fact]
    public async Task AuthorizationPipelineBehavior_RunsBeforeValidationBehavior()
    {
        FakeRequestAuthorizer authorizer = new(_ => false);
        InvocationCounter counter = new();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCQRSPipeline();
        services.AddScoped<IRequestAuthorizer>(_ => authorizer);
        services.AddSingleton(counter);
        services.AddTransient<IValidator<ProtectedCommand>, AlwaysInvalidProtectedCommandValidator>();
        services.AddTransient<ICommandHandler<ProtectedCommand, Result>, ProtectedCommandHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        Result result = await dispatcher.DispatchAsync(new ProtectedCommand());

        Assert.False(result.IsSuccess);
        Assert.Equal(0, counter.Count);
    }

    [Fact]
    public void AddOpenIdConnectEnvironmentShim_UpdatesMetadataAddressWhenAuthorityIsOverridden()
    {
        String? originalAuthority = Environment.GetEnvironmentVariable("OIDC_AUTHORITY");
        try
        {
            Environment.SetEnvironmentVariable("OIDC_AUTHORITY", "https://auth.example.org/application/o/mauren/");

            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<String, String?>
                {
                    [$"{OpenIdConnectAuthenticationConfigurationSections.Options}:Authority"] = "https://example.com",
                    [$"{OpenIdConnectAuthenticationConfigurationSections.Options}:ClientId"] = "test",
                    [$"{OpenIdConnectAuthenticationConfigurationSections.Options}:ClientSecret"] = "test",
                })
                .Build();

            ServiceCollection services = new();
            services.AddLogging();
            services.AddOpenIdConnectAuthentication(configuration);
            services.AddOpenIdConnectEnvironmentShim();

            using ServiceProvider provider = services.BuildServiceProvider();
            OpenIdConnectOptions options = provider
                .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<OpenIdConnectOptions>>()
                .Get(OpenIdConnectDefaults.AuthenticationScheme);

            Assert.Equal("https://auth.example.org/application/o/mauren/", options.Authority);
            Assert.Equal("https://auth.example.org/application/o/mauren/.well-known/openid-configuration", options.MetadataAddress);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OIDC_AUTHORITY", originalAuthority);
        }
    }

    private sealed class FakeRequestAuthorizer(Func<String, Boolean> evaluate) : IRequestAuthorizer
    {
        public List<String> RequestedPolicies { get; } = [];

        public ValueTask<Boolean> AuthorizeAsync(String policy, CancellationToken cancellationToken = default)
        {
            RequestedPolicies.Add(policy);
            return ValueTask.FromResult(evaluate(policy));
        }
    }

    private sealed class InvocationCounter
    {
        public Int32 Count { get; set; }
    }

    [AuthorizePolicy(Policies.Administrator)]
    private readonly record struct ProtectedCommand;

    private sealed class ProtectedCommandHandler(InvocationCounter counter) : ICommandHandler<ProtectedCommand, Result>
    {
        public ValueTask<Result> HandleAsync(ProtectedCommand command, CancellationToken cancellationToken = default)
        {
            counter.Count++;
            return ValueTask.FromResult(Result.Success());
        }
    }

    private sealed class AlwaysInvalidProtectedCommandValidator : IValidator<ProtectedCommand>
    {
        public IEnumerable<ValidationError> Validate(ProtectedCommand instance) =>
            [new ValidationError("Test", "Should not run when unauthorized.")];
    }

    [AuthorizePolicy(Policies.Administrator)]
    private readonly record struct ProtectedQuery;

    private sealed class ProtectedQueryHandler(InvocationCounter counter) : IQueryHandler<ProtectedQuery, Result<String>>
    {
        public ValueTask<Result<String>> HandleAsync(ProtectedQuery query, CancellationToken cancellationToken = default)
        {
            counter.Count++;
            return ValueTask.FromResult(Result<String>.Success("secret"));
        }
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
