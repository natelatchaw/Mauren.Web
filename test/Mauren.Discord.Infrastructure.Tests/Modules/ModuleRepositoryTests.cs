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
            _interactionService,
            _moduleRegistry,
            _moduleValidator);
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
    /// Verifies that duplicate top-level slash commands across two loaded plugins produce a conflict.
    /// </summary>
    [Fact]
    public async Task ValidateCommandsAsync_DetectsDuplicateSlashCommandAcrossPlugins()
    {
        IModuleRepository<IInteractionModuleBase> repo = _repository;
        await repo.LoadModulesAsync(CreateContext("plugin-a", typeof(PingModuleA)));
        await repo.LoadModulesAsync(CreateContext("plugin-b", typeof(PingModuleB)));

        IReadOnlyList<CommandConflict> conflicts = await _moduleValidator.ValidateCommandsAsync();

        CommandConflict conflict = Assert.Single(conflicts);
        Assert.Equal(CommandType.Slash, conflict.CommandType);
        Assert.Equal("PING", conflict.CommandName);
        Assert.Equal(2, conflict.Sources.Count);
        Assert.Contains(conflict.Sources, (LoadedCommandMetadata source) => source.ModuleName == nameof(PingModuleA) && source.IsTrackedByHost);
        Assert.Contains(conflict.Sources, (LoadedCommandMetadata source) => source.ModuleName == nameof(PingModuleB));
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

        IReadOnlyList<LoadedCommandMetadata> commands = await _moduleValidator.GetLoadedCommandsAsync();

        LoadedCommandMetadata command = Assert.Single(commands);
        Assert.Equal("ping", command.Name);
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
    /// Minimal stub <see cref="IPluginContext{TContract}"/> for unit testing.
    /// </summary>
    private sealed class StubPluginContext : IPluginContext<IInteractionModuleBase>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="StubPluginContext"/>.
        /// </summary>
        public StubPluginContext(String id, IReadOnlyCollection<Type> types, IServiceProvider provider)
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
}
