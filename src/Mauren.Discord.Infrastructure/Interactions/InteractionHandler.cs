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
using System.Threading;
using System.Threading.Tasks;

namespace Mauren.Discord.Infrastructure.Interactions
{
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
            _socketClient.Ready += OnReady;
            _socketClient.SlashCommandExecuted += OnSlashCommandExecuted;
            _socketClient.ModalSubmitted += OnModalSubmitted;

            _interactionService.InteractionExecuted += OnInteractionExecuted;

            return Task.CompletedTask;
        }

        /// <summary>
        /// Handles the Discord client ready event.
        /// </summary>
        /// <returns>A completed <see cref="Task"/>.</returns>
        private async Task OnReady()
        {
            return;
#if DEBUG
            IEnumerable<UInt64>? guildIds = [];// _debugOptions.CurrentValue.GuildIds;
            if (guildIds is null)
            {
                // Ensure log level is enabled
                if (_logger.IsEnabled(LogLevel.Warning))
                    _logger.Log(LogLevel.Warning, "Failed to register commands: no Guild IDs provided in configuration");
                guildIds ??= [];
            }
            foreach (UInt64 guildId in guildIds)
            {
                try
                {
                    IReadOnlyCollection<RestApplicationCommand> commands = await _interactionService
                        .RegisterCommandsToGuildAsync(guildId, deleteMissing: true);

                    foreach (RestApplicationCommand command in commands)
                        _logger.Log(LogLevel.Information, "Guild {guild} command registered: '{name}'", guildId, command.Name);
                }
                catch (Exception excpetion)
                {
                    // Ensure log level is enabled
                    if (_logger.IsEnabled(LogLevel.Warning))
                        _logger.Log(LogLevel.Warning, excpetion, "Guild {guild} command registration failed", guildId);
                }
            }
#else
            IReadOnlyCollection<RestApplicationCommand> commands = await _interactionService
                .RegisterCommandsGloballyAsync(deleteMissing: true);
#endif
        }

        /// <summary>
        /// Executes the matching slash command using its owning module's service provider.
        /// </summary>
        /// <param name="socketSlashCommand">The incoming slash command interaction.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        private async Task OnSlashCommandExecuted(SocketSlashCommand socketSlashCommand)
        {
            SearchResult<SlashCommandInfo> searchResult = _interactionService.SearchSlashCommand(socketSlashCommand);
            if (searchResult.IsSuccess is false)
                throw new InvalidOperationException($"Lookup failed for {socketSlashCommand.CommandName}: Command not found");

            SlashCommandInfo slashCommandInfo = searchResult.Command;
            ModuleInfo moduleInfo = slashCommandInfo.Module;

            IServiceProvider serviceProvider = await _moduleRegistry.GetServiceProviderAsync(moduleInfo);

            SocketInteractionContext context = new(_socketClient, socketSlashCommand);
            IResult result = await _interactionService.ExecuteCommandAsync(context, serviceProvider);
        }

        /// <summary>
        /// Executes the matching modal command using its owning module's service provider.
        /// </summary>
        /// <param name="socketModal">The incoming modal submission interaction.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        private async Task OnModalSubmitted(SocketModal socketModal)
        {
            SearchResult<ModalCommandInfo> searchResult = _interactionService.SearchModalCommand(socketModal);
            if (searchResult.IsSuccess is false)
                throw new InvalidOperationException($"Lookup failed for {socketModal.Data.CustomId}: Command not found");

            ModalCommandInfo modalCommandInfo = searchResult.Command;
            ModuleInfo moduleInfo = modalCommandInfo.Module;

            IServiceProvider serviceProvider = await _moduleRegistry.GetServiceProviderAsync(moduleInfo);

            SocketInteractionContext context = new(_socketClient, socketModal);
            IResult result = await _interactionService.ExecuteCommandAsync(context, serviceProvider);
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
            Boolean hasResponded = interactionContext.Interaction.HasResponded;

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
                    Task userMessageTask = hasResponded switch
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
        /// <summary>
        /// Searches registered modal commands for one matching the submitted modal's custom ID.
        /// </summary>
        /// <param name="interactionService">The interaction service to search.</param>
        /// <param name="socketModal">The submitted modal interaction.</param>
        /// <returns>A <see cref="SearchResult{T}"/> containing the matching <see cref="ModalCommandInfo"/> or an error.</returns>
        public static SearchResult<ModalCommandInfo> SearchModalCommand(this InteractionService interactionService, SocketModal socketModal)
        {
            ModalCommandInfo? modalCommandInfo = interactionService.ModalCommands
                .Where((ModalCommandInfo m) => m.Name == socketModal.Data.CustomId)
                .SingleOrDefault();

            return modalCommandInfo switch
            {
                ModalCommandInfo value => SearchResult<ModalCommandInfo>.FromSuccess(String.Empty, value),
                _ => SearchResult<ModalCommandInfo>.FromError(new InvalidOperationException())
            };
        }
    }
}