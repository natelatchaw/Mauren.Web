using System;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Handles <see cref="DeployCommandCommand"/> by deploying the specified command via <see cref="IModuleRepository"/>.
/// </summary>
public class DeployCommandCommandHandler : ICommandHandler<DeployCommandCommand, Result>
{
    /// <summary>
    /// Module repository used to deploy commands to Discord.
    /// </summary>
    private readonly IModuleRepository _moduleRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="DeployCommandCommandHandler"/>.
    /// </summary>
    /// <param name="moduleRepository">The module repository.</param>
    public DeployCommandCommandHandler(IModuleRepository moduleRepository)
    {
        _moduleRepository = moduleRepository;
    }

    /// <inheritdoc/>
    async ValueTask<Result> ICommandHandler<DeployCommandCommand, Result>.HandleAsync(DeployCommandCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await _moduleRepository
                .DeployCommandAsync(
                    commandMetadata: command.Command,
                    guildId: command.GuildId,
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