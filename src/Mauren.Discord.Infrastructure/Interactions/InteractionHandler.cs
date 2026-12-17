using Discord;
using Discord.Interactions;
using Discord.Rest;
using Discord.WebSocket;
using Mauren.Discord.Infrastructure.Modules;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure.Interactions;

/// <summary>
/// Background service that dispatches Discord slash commands and modals to registered modules.
/// </summary>
internal class InteractionHandler : BackgroundService
{
    /// <summary>
    /// Logger instance for interaction dispatch diagnostics.
    /// </summary>
    private readonly ILogger<InteractionHandler> _logger;

    /// <summary>
    /// The Discord socket client raising interaction events.
    /// </summary>
    private readonly DiscordSocketClient _socketClient;

    /// <summary>
    /// The Discord.Net interaction service executing commands.
    /// </summary>
    private readonly InteractionService _interactionService;

    /// <summary>
    /// Registry resolving module-scoped service providers.
    /// </summary>
    private readonly IModuleRegistry _moduleRegistry;

    /// <summary>
    /// Handler for building error embeds when command execution fails.
    /// </summary>
    private readonly IInteractionCommandErrorHandler _commandErrorHandler;
    //private readonly IAdminService _adminService;
    //private readonly IOptionsMonitor<DebugOptions> _debugOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="InteractionHandler"/>.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="client">The Discord socket client.</param>
    /// <param name="interactionService">The Discord.Net interaction service.</param>
    /// <param name="moduleRegistry">The module service provider registry.</param>
    /// <param name="exceptionHandler">The interaction command error handler.</param>
    public InteractionHandler(ILogger<InteractionHandler> logger, DiscordSocketClient client,
        InteractionService interactionService, IModuleRegistry moduleRegistry,
        //IAdminService adminService, 
        //IOptionsMonitor<DebugOptions> debugOptions
        IInteractionCommandErrorHandler exceptionHandler
        )
    {
        _logger = logger;
        _socketClient = client;
        _interactionService = interactionService;
        _moduleRegistry = moduleRegistry;
        //_adminService = adminService;
        //_debugOptions = debugOptions;
        _commandErrorHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _socketClient.SlashCommandExecuted += OnSlashCommandExecuted;
        _socketClient.ModalSubmitted += OnModalSubmitted;

        _interactionService.InteractionExecuted += OnInteractionExecuted;

        return Task.CompletedTask;
    }

    /// <summary>
    /// Executes the matching slash command using its owning module's service provider.
    /// </summary>
    /// <param name="socketSlashCommand">The incoming slash command interaction.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    private async Task OnSlashCommandExecuted(SocketSlashCommand socketSlashCommand)
    {
        SearchResult<SlashCommandInfo> searchResult = _interactionService.SearchSlashCommand(socketSlashCommand);
        if (!searchResult.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(
                    LogLevel.Error,
                    "Command lookup failed for Id '{Id}': {Reason}",
                    socketSlashCommand.Data.Id,
                    searchResult.ErrorReason);
            }

            return;
        }

        SlashCommandInfo slashCommandInfo = searchResult.Command;
        ModuleInfo moduleInfo = slashCommandInfo.Module;

        IServiceProvider serviceProvider = await _moduleRegistry.GetServiceProviderAsync(moduleInfo)
            .ConfigureAwait(false);

        SocketInteractionContext context = new(_socketClient, socketSlashCommand);
        IResult result = await _interactionService.ExecuteCommandAsync(context, serviceProvider)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(LogLevel.Error,
                    "Command execution failed for Id '{Id}': {Reason}",
                    socketSlashCommand.Data.Id,
                    result.ErrorReason);
            }
        }
    }

    /// <summary>
    /// Executes the matching modal command using its owning module's service provider.
    /// </summary>
    /// <param name="socketModal">The incoming modal submission interaction.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    private async Task OnModalSubmitted(SocketModal socketModal)
    {
        SearchResult<ModalCommandInfo> searchResult = _interactionService.SearchModalCommand(socketModal);
        if (!searchResult.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(
                    LogLevel.Error,
                    "Modal lookup failed for Id '{Id}': {Reason}",
                    socketModal.Data.CustomId,
                    searchResult.ErrorReason);
            }

            return;
        }

        ModalCommandInfo modalCommandInfo = searchResult.Command;
        ModuleInfo moduleInfo = modalCommandInfo.Module;

        IServiceProvider serviceProvider = await _moduleRegistry.GetServiceProviderAsync(moduleInfo)
            .ConfigureAwait(false);

        SocketInteractionContext context = new(_socketClient, socketModal);
        IResult result = await _interactionService.ExecuteCommandAsync(context, serviceProvider)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(LogLevel.Error,
                    "Modal execution failed for Id '{Id}': {Reason}",
                    socketModal.Data.CustomId,
                    result.ErrorReason);
            }
        }
    }

    /// <summary>
    /// Handles post-execution results and sends an error embed to the user on failure.
    /// </summary>
    /// <param name="commandInfo">Information about the executed command.</param>
    /// <param name="interactionContext">The interaction context.</param>
    /// <param name="result">The execution result.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    private async Task OnInteractionExecuted(ICommandInfo commandInfo, IInteractionContext interactionContext, IResult result)
    {
        if (result.IsSuccess) return;

        // If the result specified a command error type
        if (result.Error is InteractionCommandError interactionCommandError)
        {
            // Try to notify the user
            try
            {
                // Create an embed from the error type
                Embed? embed = _commandErrorHandler.GetUserEmbed(commandInfo, interactionContext, result);
                if (embed is null) throw new Exception();

                // Return a task representing a follow-up message
                Task userMessageTask = interactionContext.Interaction.HasResponded switch
                {
                    // The interaction has already been responded to
                    true => interactionContext.Interaction.FollowupAsync(embed: embed),
                    // The interaction has not already been responded to
                    false => interactionContext.Interaction.RespondAsync(embed: embed),
                };
                await userMessageTask;
            }
            catch (Exception exception) { }

            // Try to notify the owner
            try
            {
                /*
                // If admin messaging is disabled
                if (_adminService.AreMessagesEnabled is false) return;

                // Get the owner
                IUser user = await _adminService.GetOwnerAsync();

                // Create a DM channel with the owner
                IDMChannel channel = await user.CreateDMChannelAsync();

                // Create an embed from the error type
                Embed? embed = _commandErrorHandler.GetOwnerEmbed(commandInfo, interactionContext, result);
                if (embed is null) throw new Exception();

                // Send the message
                Task<IUserMessage> ownerMessageTask = channel.SendMessageAsync(embed: embed);
                await ownerMessageTask;
                */
            }
            catch (Exception exception) { }
        }
    }
}

/// <summary>
/// Extension methods for <see cref="InteractionService"/>.
/// </summary>
public static class Extensions
{
    /// <param name="interactionService">The interaction service to search.</param>
    extension(InteractionService interactionService)
    {
        /// <summary>
        /// Searches registered modal commands for one matching the submitted modal's custom ID.
        /// </summary>
        /// <param name="socketModal">The submitted modal interaction.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="ModalCommandInfo"/> or an error.</returns>
        public SearchResult<ModalCommandInfo> SearchModalCommand(SocketModal socketModal)
        {
            return interactionService.SearchModalCommand(socketModal.Data.CustomId);
        }

        /// <summary>
        /// Searches registered modal commands for one matching the specified modal custom ID.
        /// </summary>
        /// <param name="customId">The modal custom ID to match.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="ModalCommandInfo"/> or an error.</returns>
        public SearchResult<ModalCommandInfo> SearchModalCommand(String customId)
        {
            List<ModalCommandInfo> matches = interactionService.ModalCommands
                .Where(modalCommandInfo => String.Equals(modalCommandInfo.Name, customId, StringComparison.Ordinal))
                .ToList();

            // Switch by number of matches
            return matches.Count switch
            {
                // No matches found
                0 => SearchResult<ModalCommandInfo>.FromError(
                    new InvalidOperationException($"No modal handler found for CustomId '{customId}'")),

                // One match found
                1 => SearchResult<ModalCommandInfo>.FromSuccess(String.Empty, matches[0]),

                // Multiple matches found
                _ => SearchResult<ModalCommandInfo>.FromError(
                    new InvalidOperationException(
                        $"Ambiguous modal lookup for CustomId '{customId}': matched {matches.Count} handlers across [{String.Join(", ", matches.Select(match => $"{match.Module.Name}.{match.MethodName}"))}]")),
            };
        }
    }
}