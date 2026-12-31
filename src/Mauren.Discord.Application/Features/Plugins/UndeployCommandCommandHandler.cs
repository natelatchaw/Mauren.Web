using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Handles <see cref="UndeployCommandCommand"/> by undeploying the specified command via <see cref="IModuleRepository"/>.
/// </summary>
public class UndeployCommandCommandHandler : ICommandHandler<UndeployCommandCommand, Result>
{
    /// <summary>
    /// Module repository used to undeploy commands from Discord.
    /// </summary>
    private readonly IModuleRepository _moduleRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="UndeployCommandCommandHandler"/>.
    /// </summary>
    /// <param name="moduleRepository">The module repository.</param>
    public UndeployCommandCommandHandler(IModuleRepository moduleRepository)
    {
        _moduleRepository = moduleRepository;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<UndeployCommandCommand, Result>.HandleAsync(UndeployCommandCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await _moduleRepository
                .UndeployCommandAsync(
                    commandMetadata: command.Command,
                    guildId: command.GuildId,
                    disableLocally: command.DisableLocally,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            return Result.Success();
        }
        catch (Exception exception)
        {
            return Result.Failure(exception.Message);
        }
    }
}