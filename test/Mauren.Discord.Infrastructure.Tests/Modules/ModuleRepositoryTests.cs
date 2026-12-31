using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Mauren.Discord.Application.Abstractions.Modules;
using Mauren.Discord.Core;
using Mauren.Discord.Infrastructure.Modules;
using Mauren.Extensions.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Mauren.Discord.Infrastructure.Tests.Modules;

/// <summary>
/// Unit tests for <see cref="ModuleRepository{TContract}"/> command projection, pre-flight conflict validation, and sync guards (<c>BUG-01</c>).
/// </summary>
public sealed class ModuleRepositoryTests : IDisposable
{
    private readonly DiscordSocketClient _discordClient;
    private readonly InteractionService _interactionService;
    private readonly StubPluginLoader _pluginLoader;
    private readonly IModuleRegistry _moduleRegistry;
    private readonly IModuleValidator _moduleValidator;
    private readonly ModuleRepository<IInteractionModuleBase> _repository;
    private readonly IServiceProvider _emptyProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="ModuleRepositoryTests"/>.
    /// </summary>
    public ModuleRepositoryTests()
    {
        _discordClient = new DiscordSocketClient(new DiscordSocketConfig());
        _interactionService = new InteractionService(_discordClient.Rest);
        _pluginLoader = new StubPluginLoader();
        _moduleRegistry = new ModuleRegistry();
        _moduleValidator = new ModuleValidator(
            NullLogger<ModuleValidator>.Instance,
            _interactionService,
            _discordClient,
            _moduleRegistry);
        _repository = new ModuleRepository<IInteractionModuleBase>(
            NullLogger<ModuleRepository<IInteractionModuleBase>>.Instance,
            _pluginLoader,
            _discordClient,
            _interactionService,
            _moduleRegistry,
            _moduleValidator,
            new StubCommandStateStore());
        _emptyProvider = new ServiceCollection().BuildServiceProvider();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        (_repository as IDisposable).Dispose();
        _interactionService.Dispose();
        _discordClient.Dispose();
        (_emptyProvider as IDisposable)?.Dispose();
    }

    /// <summary>
    /// Verifies that loading an exact-case duplicate slash command across two plugins fails atomically
    /// and rolls back the conflicting plugin without disturbing the existing plugin.
    /// </summary>
    [Fact]
    public async Task LoadModulesAsync_ThrowsAndRollsBackOnExactDuplicateSlashCommandAcrossPlugins()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(PingModuleA)));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repo.LoadModulesAsync(CreateContext("plugin-b", typeof(PingModuleB))));

        Assert.True(_moduleRegistry.ContainsPlugin("plugin-a"));
        Assert.False(_moduleRegistry.ContainsPlugin("plugin-b"));
        IReadOnlyList<LocalCommandRegistration> commands = await _moduleValidator.GetLoadedCommandsAsync();
        LocalCommandRegistration remaining = Assert.Single(commands);
        Assert.Equal("plugin-a", remaining.PluginId);
    }

    /// <summary>
    /// Verifies that slash command collision detection is case-insensitive.
    /// </summary>
    [Fact]
    public async Task ValidateCommandsAsync_DetectsCaseInsensitiveSlashCommandCollision()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(PingModuleA)));
        await repo.LoadModulesAsync(CreateContext("plugin-b", typeof(MixedCasePingModule)));

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator.ValidateCommandsAsync();

        CommandConflict conflict = Assert.Single(conflicts);
        Assert.Equal(CommandType.Slash, conflict.CommandType);
        Assert.Equal(2, conflict.Sources.Count);
    }

    /// <summary>
    /// Verifies that sharing a command name across different <see cref="CommandType"/> categories does not conflict.
    /// </summary>
    [Fact]
    public async Task ValidateCommandsAsync_AllowsSameNameAcrossDifferentCommandTypes()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(MultiTypeInfoModule)));

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator.ValidateCommandsAsync();

        Assert.Empty(conflicts);
    }

    /// <summary>
    /// Verifies that two <c>[Group]</c> modules with the same group name produce a slash conflict.
    /// </summary>
    [Fact]
    public async Task ValidateCommandsAsync_DetectsDuplicateSlashGroupNames()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(AdminGroupModuleA)));
        await repo.LoadModulesAsync(CreateContext("plugin-b", typeof(AdminGroupModuleB)));

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator.ValidateCommandsAsync();

        CommandConflict conflict = Assert.Single(conflicts);
        Assert.Equal(CommandType.Slash, conflict.CommandType);
        Assert.Equal("ADMIN", conflict.CommandName);
        Assert.Equal(2, conflict.Sources.Count);
    }

    /// <summary>
    /// Verifies that a <c>[Group]</c> module and a standalone <c>[SlashCommand]</c> with the same name conflict.
    /// </summary>
    [Fact]
    public async Task ValidateCommandsAsync_DetectsGroupAndStandaloneSlashCommandCollision()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(AdminGroupModuleA)));
        await repo.LoadModulesAsync(CreateContext("plugin-b", typeof(AdminStandaloneModule)));

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator.ValidateCommandsAsync();

        CommandConflict conflict = Assert.Single(conflicts);
        Assert.Equal(CommandType.Slash, conflict.CommandType);
        Assert.Equal("ADMIN", conflict.CommandName);
    }

    /// <summary>
    /// Verifies that modules added directly to <see cref="InteractionService"/> outside <see cref="ModuleRepository{TContract}"/> are flagged as untracked.
    /// </summary>
    [Fact]
    public async Task GetLoadedCommandsAsync_FlagsUntrackedModulesAddedDirectlyToInteractionService()
    {
        await _interactionService.AddModuleAsync<PingModuleA>(_emptyProvider);

        IReadOnlyList<LocalCommandRegistration> commands = await _moduleValidator.GetLoadedCommandsAsync();

        LocalCommandRegistration command = Assert.Single(commands);
        Assert.Equal("ping", command.Command.Name);
        Assert.False(command.IsTrackedByHost);
        Assert.Null(command.PluginId);
    }

    /// <summary>
    /// Verifies that unloading one conflicting plugin resolves the conflict.
    /// </summary>
    [Fact]
    public async Task UnloadModulesAsync_RemovesConflictWhenConflictingPluginUnloads()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        IPluginContext<IInteractionModuleBase> contextA = CreateContext("plugin-a", typeof(PingModuleA));
        IPluginContext<IInteractionModuleBase> contextB = CreateContext("plugin-b", typeof(MixedCasePingModule));

        await repo.LoadModulesAsync(contextA);
        await repo.LoadModulesAsync(contextB);
        Assert.Single(await _moduleValidator.ValidateCommandsAsync());

        await repo.UnloadModulesAsync(contextB);

        Assert.Empty(await _moduleValidator.ValidateCommandsAsync());
    }

    /// <summary>
    /// Verifies that <see cref="IModuleRepository.SyncCommandsAsync"/> fails fast when the Discord client is not logged in.
    /// </summary>
    [Fact]
    public async Task SyncCommandsAsync_ThrowsWhenDiscordClientIsNotLoggedIn()
    {
        IModuleRepository repo = _repository;

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repo.SyncCommandsAsync());

        Assert.Contains("not logged in", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Verifies that nested <c>public</c> <c>[Group]</c> submodules are registered once via their parent module
    /// and not duplicated when both types appear in <see cref="IPluginContext{TContract}.Types"/>.
    /// </summary>
    [Fact]
    public async Task LoadModulesAsync_SkipsNestedGroupSubmoduleAndRegistersParentOnce()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        IPluginContext<IInteractionModuleBase> context = CreateContext(
            "plugin-nested",
            typeof(OuterGroupHostModule),
            typeof(OuterGroupHostModule.NestedSubModule));

        await repo.LoadModulesAsync(context);

        ModuleInfo topLevelModule = Assert.Single(_interactionService.Modules, (ModuleInfo module) => !module.IsSubModule);
        Assert.Equal(nameof(OuterGroupHostModule), topLevelModule.Name);
        Assert.Empty(await _moduleValidator.ValidateCommandsAsync());
    }

    /// <summary>
    /// Verifies that a mid-load failure rolls back all previously added modules for that plugin.
    /// </summary>
    [Fact]
    public async Task LoadModulesAsync_RollsBackLoadedModulesWhenMidLoadFails()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        IPluginContext<IInteractionModuleBase> context = CreateContext(
            "plugin-partial",
            typeof(PingModuleA),
            typeof(PingModuleB));

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.LoadModulesAsync(context));

        Assert.False(_moduleRegistry.ContainsPlugin("plugin-partial"));
        Assert.Empty(_interactionService.Modules);
        Assert.Empty(await _moduleValidator.GetLoadedCommandsAsync());
    }

    /// <summary>
    /// Verifies that cancellation mid-load rolls back all previously added modules for that plugin.
    /// </summary>
    [Fact]
    public async Task LoadModulesAsync_RollsBackLoadedModulesWhenCancelledMidLoad()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        using CancellationTokenSource cancellationTokenSource = new();
        IPluginContext<IInteractionModuleBase> context = new StubPluginContext(
            "plugin-cancel",
            YieldThenCancel(cancellationTokenSource),
            _emptyProvider);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repo.LoadModulesAsync(context, cancellationTokenSource.Token));

        Assert.False(_moduleRegistry.ContainsPlugin("plugin-cancel"));
        Assert.Empty(_interactionService.Modules);
        Assert.Empty(await _moduleValidator.GetLoadedCommandsAsync());
    }

    /// <summary>
    /// Verifies that loading the same plugin identifier twice unloads the previous modules cleanly without duplicates.
    /// </summary>
    [Fact]
    public async Task LoadModulesAsync_ReloadsIdempotentlyWithoutDuplicates()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        IPluginContext<IInteractionModuleBase> context = CreateContext("plugin-idempotent", typeof(PingModuleA));

        await repo.LoadModulesAsync(context);
        await repo.LoadModulesAsync(context);

        Assert.True(_moduleRegistry.ContainsPlugin("plugin-idempotent"));
        Assert.Single(_interactionService.Modules);
        Assert.Empty(await _moduleValidator.ValidateCommandsAsync());
    }

    /// <summary>
    /// Verifies that unloading a plugin sweeps rogue untracked modules belonging to that plugin.
    /// </summary>
    [Fact]
    public async Task UnloadModulesAsync_SweepsRogueUntrackedModules()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await _interactionService.AddModuleAsync<PingModuleA>(_emptyProvider);
        Assert.Single(_interactionService.Modules);

        await repo.UnloadModulesAsync(CreateContext("plugin-rogue", typeof(PingModuleA)));

        Assert.Empty(_interactionService.Modules);
        Assert.Empty(await _moduleValidator.GetLoadedCommandsAsync());
    }

    /// <summary>
    /// Verifies that concurrent load and unload operations serialize cleanly without leaving leaked modules.
    /// </summary>
    [Fact]
    public async Task LoadAndUnloadModulesAsync_SerializesConcurrentOperations()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        IPluginContext<IInteractionModuleBase> context1 = CreateContext("plugin-1", typeof(PingModuleA));
        IPluginContext<IInteractionModuleBase> context2 = CreateContext("plugin-2", typeof(AdminGroupModuleA));
        IPluginContext<IInteractionModuleBase> context3 = CreateContext("plugin-3", typeof(MultiTypeInfoModule));

        await Task.WhenAll(
            repo.LoadModulesAsync(context1),
            repo.LoadModulesAsync(context2),
            repo.LoadModulesAsync(context3));

        Assert.Equal(3, _interactionService.Modules.Count);

        await Task.WhenAll(
            repo.UnloadModulesAsync(context1),
            repo.UnloadModulesAsync(context2),
            repo.UnloadModulesAsync(context3));

        Assert.Empty(_interactionService.Modules);
        Assert.Empty(await _moduleValidator.GetLoadedCommandsAsync());
    }

    /// <summary>
    /// Verifies that unloading and reloading a plugin module with modal and component interactions
    /// does not fail with duplicate command map entries.
    /// </summary>
    [Fact]
    public async Task UnloadAndReloadModulesAsync_AllowsReRegisteringModalAndComponentInteractions()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;

        await repo.LoadModulesAsync(CreateContext("plugin-modal-v1", typeof(ModalAndComponentModule)));
        Assert.Single(_interactionService.ModalCommands);
        Assert.Single(_interactionService.ComponentCommands);

        await repo.UnloadModulesAsync(CreateContext("plugin-modal-v1", typeof(ModalAndComponentModule)));
        Assert.Empty(_interactionService.ModalCommands);
        Assert.Empty(_interactionService.ComponentCommands);

        await repo.LoadModulesAsync(CreateContext("plugin-modal-v2", typeof(ModalAndComponentModule)));
        Assert.Single(_interactionService.ModalCommands);
        Assert.Single(_interactionService.ComponentCommands);
    }

    /// <summary>
    /// Yields a valid module type, cancels <paramref name="cancellationTokenSource"/>, and yields a second type.
    /// </summary>
    private static IEnumerable<Type> YieldThenCancel(CancellationTokenSource cancellationTokenSource)
    {
        yield return typeof(PingModuleA);
        cancellationTokenSource.Cancel();
        yield return typeof(AdminStandaloneModule);
    }

    /// <summary>
    /// Creates an in-memory <see cref="IPluginContext{TContract}"/> for the specified module types.
    /// </summary>
    private IPluginContext<IInteractionModuleBase> CreateContext(String pluginId, params Type[] types)
    {
        return new StubPluginContext(pluginId, types, _emptyProvider);
    }

    /// <summary>
    /// Test module A defining a <c>/ping</c> slash command.
    /// </summary>
    public sealed class PingModuleA : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Sample ping command.
        /// </summary>
        [SlashCommand("ping", "Ping from A")]
        public Task PingAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test module B defining a duplicate <c>/ping</c> slash command.
    /// </summary>
    public sealed class PingModuleB : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Sample ping command.
        /// </summary>
        [SlashCommand("ping", "Ping from B")]
        public Task PingAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test module defining a mixed-case <c>/Ping</c> slash command.
    /// </summary>
    public sealed class MixedCasePingModule : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Sample mixed-case ping command.
        /// </summary>
        [SlashCommand("Ping", "Mixed case ping")]
        public Task PingAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test module defining slash, user, and message commands sharing the name <c>info</c>.
    /// </summary>
    public sealed class MultiTypeInfoModule : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Slash info command.
        /// </summary>
        [SlashCommand("info", "Slash info")]
        public Task SlashInfoAsync() => Task.CompletedTask;

        /// <summary>
        /// User context info command.
        /// </summary>
        [UserCommand("info")]
        public Task UserInfoAsync(IUser user) => Task.CompletedTask;

        /// <summary>
        /// Message context info command.
        /// </summary>
        [MessageCommand("info")]
        public Task MessageInfoAsync(IMessage message) => Task.CompletedTask;
    }

    /// <summary>
    /// Test group module A defining the <c>admin</c> slash group.
    /// </summary>
    [Group("admin", "Admin group A")]
    public sealed class AdminGroupModuleA : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Status subcommand.
        /// </summary>
        [SlashCommand("status", "Status A")]
        public Task StatusAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test group module B defining a duplicate <c>admin</c> slash group.
    /// </summary>
    [Group("admin", "Admin group B")]
    public sealed class AdminGroupModuleB : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Status subcommand.
        /// </summary>
        [SlashCommand("reload", "Reload B")]
        public Task ReloadAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test standalone module defining a top-level <c>/admin</c> slash command.
    /// </summary>
    public sealed class AdminStandaloneModule : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Standalone admin command.
        /// </summary>
        [SlashCommand("admin", "Standalone admin")]
        public Task AdminAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Test module containing a nested <c>public</c> <c>[Group]</c> submodule.
    /// </summary>
    [Group("outer", "Outer group")]
    public sealed class OuterGroupHostModule : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Nested subcommand group discovered automatically by Discord.Net.
        /// </summary>
        [Group("sub", "Nested subcommand group")]
        public sealed class NestedSubModule : InteractionModuleBase<SocketInteractionContext>
        {
            /// <summary>
            /// Nested subcommand.
            /// </summary>
            [SlashCommand("run", "Run nested command")]
            public Task RunAsync() => Task.CompletedTask;
        }
    }

    /// <summary>
    /// Minimal stub <see cref="IPluginLoader{TContract}"/> for unit testing.
    /// </summary>
    private sealed class StubPluginLoader : IPluginLoader<IInteractionModuleBase>
    {
        /// <inheritdoc/>
        public IReadOnlyCollection<IPluginContext<IInteractionModuleBase>> Plugins => [];

        /// <inheritdoc/>
        public IDisposable Subscribe(IPluginLifecycleHandler<IInteractionModuleBase> handler) => new NoopDisposable();

        /// <inheritdoc/>
        public Boolean TryGetPlugin(String id, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out IPluginContext<IInteractionModuleBase> plugin)
        {
            plugin = null;
            return false;
        }

        /// <inheritdoc/>
        public Task ScanAsync(IFileProvider fileProvider, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc/>
        public Task ScanAsync(IFileProvider fileProvider, String subpath, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc/>
        public Task<String> LoadAsync(IFileInfo file, CancellationToken cancellationToken = default) =>
            Task.FromResult(String.Empty);

        /// <inheritdoc/>
        public Task UnloadAsync(String id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <inheritdoc/>
        public Task UnloadAllAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    /// <summary>
    /// Test modal payload for modal interaction reload tests.
    /// </summary>
    private sealed class TestModal : IModal
    {
        /// <inheritdoc/>
        public String Title => "Test Modal";
    }

    /// <summary>
    /// Test module defining modal and component interactions.
    /// </summary>
    private sealed class ModalAndComponentModule : InteractionModuleBase<SocketInteractionContext>
    {
        /// <summary>
        /// Sample modal handler.
        /// </summary>
        [ModalInteraction("plugin_audio_search_modal")]
        public Task HandleModalAsync(TestModal modal) => Task.CompletedTask;

        /// <summary>
        /// Sample component handler.
        /// </summary>
        [ComponentInteraction("plugin_audio_button")]
        public Task HandleButtonAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Minimal stub <see cref="IPluginContext{TContract}"/> for unit testing.
    /// </summary>
    private sealed class StubPluginContext : IPluginContext<IInteractionModuleBase>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="StubPluginContext"/>.
        /// </summary>
        public StubPluginContext(String id, IEnumerable<Type> types, IServiceProvider provider)
        {
            Id = id;
            Types = types;
            Provider = provider;
            EntryAssembly = typeof(StubPluginContext).Assembly;
            Context = AssemblyLoadContext.Default;
            SourceFile = new NotFoundFileInfo(id);
            LoadedAt = DateTimeOffset.UtcNow;
        }

        /// <inheritdoc/>
        public String Id { get; }

        /// <inheritdoc/>
        public IEnumerable<Type> Types { get; }

        /// <inheritdoc/>
        public AssemblyLoadContext Context { get; }

        /// <inheritdoc/>
        public IServiceProvider Provider { get; }

        /// <inheritdoc/>
        public Assembly EntryAssembly { get; }

        /// <inheritdoc/>
        public IFileInfo SourceFile { get; }

        /// <inheritdoc/>
        public DateTimeOffset LoadedAt { get; }
    }

    /// <summary>
    /// No-op <see cref="IDisposable"/> returned by <see cref="StubPluginLoader.Subscribe"/>.
    /// </summary>
    private sealed class NoopDisposable : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() { }
    }

    /// <summary>
    /// In-memory stub <see cref="ICommandStateStore"/> for unit testing.
    /// </summary>
    private sealed class StubCommandStateStore : ICommandStateStore
    {
        /// <inheritdoc/>
        public Boolean IsDisabled(String key) => false;

        /// <inheritdoc/>
        public Boolean IsDisabled(CommandMetadata commandMetadata) => false;

        /// <inheritdoc/>
        public CommandOverrideEntry? GetOverride(String key) => null;

        /// <inheritdoc/>
        public IReadOnlyDictionary<String, CommandOverrideEntry> GetAllOverrides() =>
            new Dictionary<String, CommandOverrideEntry>(StringComparer.OrdinalIgnoreCase);

        /// <inheritdoc/>
        public Task SetDisabledAsync(
            String key,
            Boolean isDisabled,
            String? reason = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task SetScopePolicyAsync(
            String key,
            CommandScopePolicy scopePolicy,
            IReadOnlyList<UInt64>? allowedGuildIds = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
