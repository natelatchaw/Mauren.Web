using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Application.Features.Plugins;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Plugins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Plugins;

public sealed class UserPluginAuthorizationTests
{
    [Fact]
    public void Scan_ExtractsRouteAuthorizationAttributesFromComponentTypes()
    {
        IReadOnlyList<PluginPageAuthorization> scanned =
            PluginPageAuthorizationScanner.Scan(typeof(UserPluginAuthorizationTests).Assembly);

        PluginPageAuthorization? publicPage = Assert.Single(scanned, p => p.Route == "/plugins/test/public");
        Assert.False(publicPage.RequiresAuthentication);
        Assert.Empty(publicPage.Policies);

        PluginPageAuthorization? authPage = Assert.Single(scanned, p => p.Route == "/plugins/test/auth");
        Assert.True(authPage.RequiresAuthentication);
        Assert.Empty(authPage.Policies);

        PluginPageAuthorization? adminPage = Assert.Single(scanned, p => p.Route == "/plugins/test/admin");
        Assert.True(adminPage.RequiresAuthentication);
        Assert.Equal([Policies.Administrator], adminPage.Policies);
    }

    [Fact]
    public async Task HandleAsync_FiltersPluginsByEntrypointAuthorization()
    {
        PluginManifest[] manifests =
        [
            CreateManifest("public", "Public", "/plugins/test/public", requiresAuth: false),
            CreateManifest("auth", "Authenticated", "/plugins/test/auth", requiresAuth: true),
            CreateManifest("user", "User Only", "/plugins/test/user", requiresAuth: true, Policies.User),
            CreateManifest("admin", "Admin Only", "/plugins/test/admin", requiresAuth: true, Policies.Administrator),
        ];

        StubPluginRepository repository = new(manifests);

        // Anonymous user sees only public
        IQueryHandler<GetUserPluginsQuery, Result<IReadOnlyList<UserPluginNavigationItem>>> anonHandler =
            new GetUserPluginsQueryHandler(
                repository,
                new StubCurrentUser(isAuthenticated: false),
                new StubRequestAuthorizer(_ => false));

        Result<IReadOnlyList<UserPluginNavigationItem>> anonResult =
            await anonHandler.HandleAsync(new GetUserPluginsQuery());

        Assert.True(anonResult.IsSuccess);
        Assert.Collection(anonResult.Value!,
            item => Assert.Equal("Public", item.Name));

        // Standard user sees Authenticated, Public, User Only
        IQueryHandler<GetUserPluginsQuery, Result<IReadOnlyList<UserPluginNavigationItem>>> userHandler =
            new GetUserPluginsQueryHandler(
                repository,
                new StubCurrentUser(isAuthenticated: true),
                new StubRequestAuthorizer(policy => policy == Policies.User));

        Result<IReadOnlyList<UserPluginNavigationItem>> userResult =
            await userHandler.HandleAsync(new GetUserPluginsQuery());

        Assert.True(userResult.IsSuccess);
        Assert.Collection(userResult.Value!,
            item => Assert.Equal("Authenticated", item.Name),
            item => Assert.Equal("Public", item.Name),
            item => Assert.Equal("User Only", item.Name));

        // Admin sees all 4
        IQueryHandler<GetUserPluginsQuery, Result<IReadOnlyList<UserPluginNavigationItem>>> adminHandler =
            new GetUserPluginsQueryHandler(
                repository,
                new StubCurrentUser(isAuthenticated: true),
                new StubRequestAuthorizer(_ => true));

        Result<IReadOnlyList<UserPluginNavigationItem>> adminResult =
            await adminHandler.HandleAsync(new GetUserPluginsQuery());

        Assert.True(adminResult.IsSuccess);
        Assert.Equal(4, adminResult.Value!.Count);
    }

    private static PluginManifest CreateManifest(
        String id,
        String name,
        String entrypoint,
        Boolean requiresAuth,
        params String[] policies) => new()
        {
            Id = id,
            Subpath = id,
            Metadata = new PluginMetadata
            {
                Name = name,
                Entrypoint = entrypoint,
            },
            PageAuthorizations =
            [
                new PluginPageAuthorization
                {
                    Route = entrypoint,
                    RequiresAuthentication = requiresAuth,
                    Policies = policies,
                },
            ],
        };

    private sealed class StubPluginRepository(IEnumerable<PluginManifest> manifests) : IPluginRepository
    {
        public event Action? PluginsChanged { add { } remove { } }
        public Task LoadAsync(String subpath, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UnloadAsync(String subpath, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UnloadAllAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<PluginManifest> GetMetadata(String pluginId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IEnumerable<PluginManifest>> GetAllMetadata(CancellationToken cancellationToken = default) =>
            Task.FromResult(manifests);
        public Task<IReadOnlyList<String>> FindConflictingSubpathsAsync(String subpath, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<String>>([]);
    }

    private sealed class StubCurrentUser(Boolean isAuthenticated) : ICurrentUser
    {
        public Boolean IsAuthenticated { get; } = isAuthenticated;
        public String? UserId => IsAuthenticated ? "user-1" : null;
        public String? UserName => IsAuthenticated ? "user" : null;
        public String? Email => null;
        public Boolean IsInRole(String role) => false;
    }

    private sealed class StubRequestAuthorizer(Func<String, Boolean> authorize) : IRequestAuthorizer
    {
        public ValueTask<Boolean> AuthorizeAsync(String policy, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(authorize(policy));
    }

    [Route("/plugins/test/public")]
    [AllowAnonymous]
    public sealed class TestPublicPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) { }
    }

    [Route("/plugins/test/auth")]
    [Authorize]
    public sealed class TestAuthPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) { }
    }

    [Route("/plugins/test/admin")]
    [Authorize(Policy = Policies.Administrator)]
    public sealed class TestAdminPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) { }
    }
}
