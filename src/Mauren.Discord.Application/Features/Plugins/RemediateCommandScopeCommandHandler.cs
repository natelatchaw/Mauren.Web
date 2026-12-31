using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Handles <see cref="RemediateCommandScopeCommand"/> by deploying/undeploying across scopes to eliminate duplicates.
/// </summary>
public class RemediateCommandScopeCommandHandler : ICommandHandler<RemediateCommandScopeCommand, Result>
{
    /// <summary>
    /// Module repository used to deploy and undeploy commands across Discord scopes.
    /// </summary>
    private readonly IModuleRepository _moduleRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="RemediateCommandScopeCommandHandler"/>.
    /// </summary>
    /// <param name="moduleRepository">The module repository.</param>
    public RemediateCommandScopeCommandHandler(IModuleRepository moduleRepository)
    {
        _moduleRepository = moduleRepository;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<RemediateCommandScopeCommand, Result>.HandleAsync(
        RemediateCommandScopeCommand command, CancellationToken cancellationToken)
    {
        try
        {
            switch (command.Action)
            {
                case ScopeRemediationAction.MoveGlobalToGuild:
                    await _moduleRepository
                        .DeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: command.GuildId,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await _moduleRepository
                        .UndeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: null,
                            disableLocally: false,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case ScopeRemediationAction.MoveGuildToGlobal:
                    await _moduleRepository
                        .DeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: null,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await _moduleRepository
                        .UndeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: command.GuildId,
                            disableLocally: false,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case ScopeRemediationAction.RemoveGlobalKeepGuild:
                    await _moduleRepository
                        .UndeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: null,
                            disableLocally: false,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case ScopeRemediationAction.RemoveGuildKeepGlobal:
                    await _moduleRepository
                        .UndeployCommandAsync(
                            commandMetadata: command.Command,
                            guildId: command.GuildId,
                            disableLocally: false,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    break;

                default:
                    throw new NotSupportedException();
            }

            return Result.Success();
        }
        catch (Exception exception)
        {
            return Result.Failure(exception.Message);
        }
    }
}