using System;
using System.Threading.Tasks;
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
    /// Minimal <see cref="IModal"/> implementation for testing modal registration.
    /// </summary>
    public sealed class FeedbackModal : IModal
    {
        /// <inheritdoc/>
        public String Title => "Feedback";
    }
}
