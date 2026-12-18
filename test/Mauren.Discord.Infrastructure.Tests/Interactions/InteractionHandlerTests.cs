using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Mauren.Discord.Infrastructure.Interactions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Interactions;

/// <summary>
/// Unit tests for <see cref="Extensions.SearchModalCommand(InteractionService, String)"/> (<c>BUG-08</c>).
/// </summary>
public sealed class InteractionHandlerTests : IDisposable
{
    private readonly DiscordSocketClient _discordClient;
    private readonly InteractionService _interactionService;
    private readonly IServiceProvider _emptyProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="InteractionHandlerTests"/>.
    /// </summary>
    public InteractionHandlerTests()
    {
        _discordClient = new DiscordSocketClient(new DiscordSocketConfig());
        _interactionService = new InteractionService(_discordClient.Rest);
        _emptyProvider = new ServiceCollection().BuildServiceProvider();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _interactionService.Dispose();
        _discordClient.Dispose();
        (_emptyProvider as IDisposable)?.Dispose();
    }

    /// <summary>
    /// Verifies that a unique modal handler returns a successful <see cref="SearchResult{T}"/>.
    /// </summary>
    [Fact]
    public async Task SearchModalCommand_ReturnsSuccessWhenSingleHandlerMatches()
    {
        await _interactionService.AddModuleAsync<FeedbackModalModuleA>(_emptyProvider);

        SearchResult<ModalCommandInfo> result = _interactionService.SearchModalCommand("feedback");

        Assert.True(result.IsSuccess);
        Assert.Equal(nameof(FeedbackModalModuleA), result.Command.Module.Name);
    }

    /// <summary>
    /// Verifies that an unmatched modal custom ID returns a descriptive failure result.
    /// </summary>
    [Fact]
    public void SearchModalCommand_ReturnsFailureWhenNoHandlerMatches()
    {
        SearchResult<ModalCommandInfo> result = _interactionService.SearchModalCommand("missing_modal");

        Assert.False(result.IsSuccess);
        Assert.Contains("missing_modal", result.ErrorReason, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies that duplicate modal handlers return an ambiguity error listing all colliding modules
    /// instead of throwing an unhandled <see cref="InvalidOperationException"/>.
    /// </summary>
    [Fact]
    public async Task SearchModalCommand_ReturnsAmbiguityErrorListingCollidingModulesWhenDuplicateHandlersExist()
    {
        await _interactionService.AddModuleAsync<FeedbackModalModuleA>(_emptyProvider);
        try
        {
            await _interactionService.AddModuleAsync<FeedbackModalModuleB>(_emptyProvider);
        }
        catch (InvalidOperationException)
        {
            // Discord.Net throws after registering the duplicate ModalCommandInfo in ModalCommands
        }

        SearchResult<ModalCommandInfo> result = _interactionService.SearchModalCommand("feedback");

        Assert.False(result.IsSuccess);
        Assert.Contains("Ambiguous", result.ErrorReason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(nameof(FeedbackModalModuleA), result.ErrorReason, StringComparison.Ordinal);
        Assert.Contains(nameof(FeedbackModalModuleB), result.ErrorReason, StringComparison.Ordinal);
    }

    /// <summary>
    /// Test modal module A handling <c>feedback</c>.
    /// </summary>
    public sealed class FeedbackModalModuleA : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Modal handler A.
        /// </summary>
        [ModalInteraction("feedback")]
        public Task HandleAsync(FeedbackModal modal) => Task.CompletedTask;
    }

    /// <summary>
    /// Test modal module B also handling <c>feedback</c>.
    /// </summary>
    public sealed class FeedbackModalModuleB : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Modal handler B.
        /// </summary>
        [ModalInteraction("feedback")]
        public Task HandleAsync(FeedbackModal modal) => Task.CompletedTask;
    }

    /// <summary>
    /// Verifies that a top-level slash command parameter decorated with <see cref="AutocompleteAttribute"/>
    /// is resolved by <see cref="Extensions.SearchAutocompleteSlashCommand"/> and executes successfully.
    /// </summary>
    [Fact]
    public async Task SearchAutocompleteSlashCommand_ResolvesTopLevelSlashCommandWithAutocompleteHandler()
    {
        await _interactionService.AddModuleAsync<PlaySlashModule>(_emptyProvider);

        Assert.Empty(_interactionService.Modules.SelectMany(m => m.AutocompleteCommands));

        IAutocompleteInteraction interaction = CreateAutocompleteInteraction("play", "query", "test");
        SearchResult<AutocompleteCommandInfo> autocompleteSearch = _interactionService.SearchAutocompleteCommand(interaction);
        Assert.False(autocompleteSearch.IsSuccess);

        SearchResult<SlashCommandInfo> slashSearch = _interactionService.SearchAutocompleteSlashCommand(interaction);
        Assert.True(slashSearch.IsSuccess, slashSearch.ErrorReason);
        Assert.Equal(nameof(PlaySlashModule), slashSearch.Command.Module.Name);

        IInteractionContext context = CreateInteractionContext(interaction);
        IResult executeResult = await _interactionService.ExecuteCommandAsync(context, _emptyProvider);
        Assert.True(executeResult.IsSuccess, executeResult.ErrorReason);
    }

    /// <summary>
    /// Verifies that a grouped slash command parameter decorated with <see cref="AutocompleteAttribute"/>
    /// is resolved by <see cref="Extensions.SearchAutocompleteSlashCommand"/> and executes successfully.
    /// </summary>
    [Fact]
    public async Task SearchAutocompleteSlashCommand_ResolvesGroupedSlashCommandWithAutocompleteHandler()
    {
        await _interactionService.AddModuleAsync<MusicGroupModule>(_emptyProvider);

        IAutocompleteInteraction interaction = CreateAutocompleteInteraction(
            "music",
            "query",
            "test",
            subcommandNames: ["play"]);

        SearchResult<SlashCommandInfo> slashSearch = _interactionService.SearchAutocompleteSlashCommand(interaction);
        Assert.True(slashSearch.IsSuccess, slashSearch.ErrorReason);
        Assert.Equal(nameof(MusicGroupModule), slashSearch.Command.Module.Name);

        IInteractionContext context = CreateInteractionContext(interaction);
        IResult executeResult = await _interactionService.ExecuteCommandAsync(context, _emptyProvider);
        Assert.True(executeResult.IsSuccess, executeResult.ErrorReason);
    }

    /// <summary>
    /// Verifies that an unmatched command or parameter without an autocomplete handler returns a failure result.
    /// </summary>
    [Fact]
    public async Task SearchAutocompleteSlashCommand_ReturnsFailureWhenNoAutocompleteHandlerMatches()
    {
        await _interactionService.AddModuleAsync<PlaySlashModule>(_emptyProvider);

        IAutocompleteInteraction missingCommand = CreateAutocompleteInteraction("missing", "query", "test");
        SearchResult<SlashCommandInfo> missingCommandResult = _interactionService.SearchAutocompleteSlashCommand(missingCommand);
        Assert.False(missingCommandResult.IsSuccess);

        IAutocompleteInteraction missingOption = CreateAutocompleteInteraction("play", "other", "test");
        SearchResult<SlashCommandInfo> missingOptionResult = _interactionService.SearchAutocompleteSlashCommand(missingOption);
        Assert.False(missingOptionResult.IsSuccess);
    }

    /// <summary>
    /// Verifies that duplicate slash command autocomplete handlers return an ambiguity error listing colliding modules.
    /// </summary>
    [Fact]
    public async Task SearchAutocompleteSlashCommand_ReturnsAmbiguityErrorWhenDuplicateHandlersExist()
    {
        await _interactionService.AddModuleAsync<PlaySlashModule>(_emptyProvider);
        try
        {
            await _interactionService.AddModuleAsync<DuplicatePlaySlashModule>(_emptyProvider);
        }
        catch (InvalidOperationException)
        {
            // Discord.Net throws when registering a duplicate SlashCommandInfo
        }

        IAutocompleteInteraction interaction = CreateAutocompleteInteraction("play", "query", "test");
        SearchResult<SlashCommandInfo> result = _interactionService.SearchAutocompleteSlashCommand(interaction);

        Assert.False(result.IsSuccess);
        Assert.Contains("Ambiguous", result.ErrorReason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(nameof(PlaySlashModule), result.ErrorReason, StringComparison.Ordinal);
        Assert.Contains(nameof(DuplicatePlaySlashModule), result.ErrorReason, StringComparison.Ordinal);
    }

    /// <summary>
    /// Minimal <see cref="IModal"/> implementation for testing modal registration.
    /// </summary>
    public sealed class FeedbackModal : IModal
    {
        /// <inheritdoc/>
        public String Title => "Feedback";
    }

    public sealed class PlaySlashModule : InteractionModuleBase<SocketInteractionContext>
    {
        [SlashCommand("play", "Play audio")]
        public Task PlayAsync([Autocomplete(typeof(PlayQueryAutocompleteHandler))] String query)
            => Task.CompletedTask;
    }

    public sealed class DuplicatePlaySlashModule : InteractionModuleBase<SocketInteractionContext>
    {
        [SlashCommand("play", "Duplicate play audio")]
        public Task PlayAsync([Autocomplete(typeof(PlayQueryAutocompleteHandler))] String query)
            => Task.CompletedTask;
    }

    [Group("music", "Music commands")]
    public sealed class MusicGroupModule : InteractionModuleBase<SocketInteractionContext>
    {
        [SlashCommand("play", "Play audio")]
        public Task PlayAsync([Autocomplete(typeof(PlayQueryAutocompleteHandler))] String query)
            => Task.CompletedTask;
    }

    public sealed class PlayQueryAutocompleteHandler : AutocompleteHandler
    {
        public override Task<AutocompletionResult> GenerateSuggestionsAsync(
            IInteractionContext context,
            IAutocompleteInteraction autocompleteInteraction,
            IParameterInfo parameter,
            IServiceProvider services)
        {
            return Task.FromResult(AutocompletionResult.FromSuccess(new List<AutocompleteResult>
            {
                new("Test", "test"),
            }));
        }
    }

    private static IAutocompleteInteraction CreateAutocompleteInteraction(
        String commandName,
        String optionName,
        String optionValue,
        IReadOnlyList<String>? subcommandNames = null)
    {
        List<AutocompleteOption> options = [];
        if (subcommandNames is not null)
        {
            foreach (String subcommandName in subcommandNames)
            {
                options.Add(CreateAutocompleteOption(ApplicationCommandOptionType.SubCommand, subcommandName, null!, false));
            }
        }

        AutocompleteOption current = CreateAutocompleteOption(ApplicationCommandOptionType.String, optionName, optionValue, true);
        options.Add(current);

        IAutocompleteInteractionData data = CreateProxy<IAutocompleteInteractionData>(method => method.Name switch
        {
            "get_CommandName" => commandName,
            "get_Current" => current,
            "get_Options" => options.AsReadOnly(),
            _ => GetDefaultValue(method.ReturnType),
        });

        return CreateProxy<IAutocompleteInteraction>(method => method.Name switch
        {
            "get_Data" => data,
            "get_Type" => InteractionType.ApplicationCommandAutocomplete,
            "RespondAsync" => Task.CompletedTask,
            _ => GetDefaultValue(method.ReturnType),
        });
    }

    private static AutocompleteOption CreateAutocompleteOption(
        ApplicationCommandOptionType type,
        String name,
        Object value,
        Boolean focused)
    {
        return (AutocompleteOption)Activator.CreateInstance(
            typeof(AutocompleteOption),
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            binder: null,
            args: [type, name, value, focused],
            culture: null)!;
    }

    private static IInteractionContext CreateInteractionContext(IDiscordInteraction interaction)
    {
        return CreateProxy<IInteractionContext>(method => method.Name switch
        {
            "get_Interaction" => interaction,
            _ => GetDefaultValue(method.ReturnType),
        });
    }

    private static T CreateProxy<T>(Func<MethodInfo, Object?> handler) where T : class
    {
        T proxy = DispatchProxy.Create<T, LambdaDispatchProxy>();
        ((LambdaDispatchProxy)(Object)proxy).Handler = handler;
        return proxy;
    }

    private static Object? GetDefaultValue(Type type)
    {
        if (type == typeof(void)) return null;
        if (type == typeof(Task)) return Task.CompletedTask;
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }

    private class LambdaDispatchProxy : DispatchProxy
    {
        public Func<MethodInfo, Object?>? Handler { get; set; }

        protected override Object? Invoke(MethodInfo? targetMethod, Object?[]? args)
        {
            return targetMethod is null ? null : Handler?.Invoke(targetMethod);
        }
    }
}
