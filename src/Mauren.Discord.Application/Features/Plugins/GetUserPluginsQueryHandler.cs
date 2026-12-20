using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Plugins;
using Mauren.Discord.Core;

namespace Mauren.Discord.Application.Features.Plugins;

/// <inheritdoc/>
public sealed class GetUserPluginsQueryHandler : IQueryHandler<GetUserPluginsQuery, Result<IReadOnlyList<UserPluginNavigationItem>>>
{
    /// <summary>
    /// The repository used to retrieve plugin metadata.
    /// </summary>
    private readonly IPluginRepository _pluginRepository;

    /// <summary>
    /// The current authenticated user context.
    /// </summary>
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// The authorizer used to evaluate named authorization policies.
    /// </summary>
    private readonly IRequestAuthorizer _requestAuthorizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetUserPluginsQueryHandler"/> class.
    /// </summary>
    /// <param name="pluginRepository">The plugin repository.</param>
    /// <param name="currentUser">The current user context.</param>
    /// <param name="requestAuthorizer">The policy authorizer.</param>
    public GetUserPluginsQueryHandler(
        IPluginRepository pluginRepository,
        ICurrentUser currentUser,
        IRequestAuthorizer requestAuthorizer)
    {
        _pluginRepository = pluginRepository;
        _currentUser = currentUser;
        _requestAuthorizer = requestAuthorizer;
    }

    /// <inheritdoc/>
    async ValueTask<Result<IReadOnlyList<UserPluginNavigationItem>>> IQueryHandler<GetUserPluginsQuery, Result<IReadOnlyList<UserPluginNavigationItem>>>.HandleAsync(
        GetUserPluginsQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            IEnumerable<PluginManifest> manifests = await _pluginRepository
                .GetAllMetadata(cancellationToken)
                .ConfigureAwait(false);

            List<UserPluginNavigationItem> items = [];

            foreach (PluginManifest manifest in manifests
                .Where((PluginManifest m) => String.IsNullOrWhiteSpace(m.Metadata?.Entrypoint) is false)
                .OrderBy((PluginManifest m) => m.Metadata?.Name ?? m.Id, StringComparer.OrdinalIgnoreCase))
            {
                String entrypoint = manifest.Metadata!.Entrypoint!;
                if (await CanAccessEntrypointAsync(manifest, entrypoint, cancellationToken).ConfigureAwait(false))
                {
                    items.Add(new UserPluginNavigationItem(
                        manifest.Metadata.Name ?? manifest.Id,
                        entrypoint,
                        manifest.Metadata.Icon));
                }
            }

            return Result<IReadOnlyList<UserPluginNavigationItem>>.Success(items);
        }
        catch (Exception exception)
        {
            return Result<IReadOnlyList<UserPluginNavigationItem>>.Failure(exception.Message);
        }
    }

    private async ValueTask<Boolean> CanAccessEntrypointAsync(
        PluginManifest manifest,
        String entrypoint,
        CancellationToken cancellationToken)
    {
        String normalizedEntrypoint = entrypoint.TrimEnd('/');
        PluginPageAuthorization? pageAuth = manifest.PageAuthorizations.FirstOrDefault(
            (PluginPageAuthorization p) => String.Equals(p.Route.TrimEnd('/'), normalizedEntrypoint, StringComparison.OrdinalIgnoreCase));

        if (pageAuth is null || pageAuth.RequiresAuthentication is false)
        {
            return true;
        }

        if (_currentUser.IsAuthenticated is false)
        {
            return false;
        }

        foreach (String policy in pageAuth.Policies)
        {
            if (await _requestAuthorizer.AuthorizeAsync(policy, cancellationToken).ConfigureAwait(false) is false)
            {
                return false;
            }
        }

        return true;
    }
}
