using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System;
using Discord.Interactions;
using Discord.Rest;
using Discord.WebSocket;
using Discord;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Modules;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
    /// Store checking whether invoked commands are locally disabled.
    /// </summary>
    private readonly ICommandStateStore _commandStateStore;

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
    /// <param name="commandStateStore">The local command state store.</param>
    public InteractionHandler(ILogger<InteractionHandler> logger, DiscordSocketClient client,
        InteractionService interactionService, IModuleRegistry moduleRegistry,
        IInteractionCommandErrorHandler exceptionHandler, ICommandStateStore commandStateStore)
    {
        _logger = logger;
        _socketClient = client;
        _interactionService = interactionService;
        _moduleRegistry = moduleRegistry;
        _commandErrorHandler = exceptionHandler;
        _commandStateStore = commandStateStore;
    }

    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _socketClient.SlashCommandExecuted += OnSlashCommandExecuted;
        _socketClient.ModalSubmitted += OnModalSubmitted;
        _socketClient.AutocompleteExecuted += OnAutoCompleteExecuted;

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

        if (_moduleRegistry.TryGetMetadata(slashCommandInfo, out CommandMetadata? commandMetadata) &&
            _commandStateStore.IsDisabled(commandMetadata))
        {
            await socketSlashCommand
                .RespondAsync("This command is currently disabled.", ephemeral: true)
                .ConfigureAwait(false);

            return;
        }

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
    /// Executes the matching autocomplete handler using its owning module's service provider.
    /// </summary>
    /// <param name="socketAutocompleteInteraction">The incoming autocomplete interaction.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    private async Task OnAutoCompleteExecuted(SocketAutocompleteInteraction socketAutocompleteInteraction)
    {
        ModuleInfo? moduleInfo = _interactionService
            .ResolveAutocompleteModule(socketAutocompleteInteraction, out String? lookupErrorReason);

        if (moduleInfo is null)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(
                    LogLevel.Error,
                    "Autocomplete lookup failed for Id '{Id}': {Reason}",
                    socketAutocompleteInteraction.Data.CommandId,
                    lookupErrorReason);
            }

            return;
        }

        IServiceProvider serviceProvider = await _moduleRegistry.GetServiceProviderAsync(moduleInfo)
            .ConfigureAwait(false);

        SocketInteractionContext context = new(_socketClient, socketAutocompleteInteraction);
        IResult result = await _interactionService.ExecuteCommandAsync(context, serviceProvider)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                _logger.Log(LogLevel.Error,
                    "Autocomplete execution failed for Id '{Id}': {Reason}",
                    socketAutocompleteInteraction.Data.CommandId,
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