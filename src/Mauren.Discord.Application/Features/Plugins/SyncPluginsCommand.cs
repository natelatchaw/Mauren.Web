using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a command to synchronize loaded plugin interaction commands with Discord.
/// </summary>
/// <param name="GuildId">The optional guild identifier to scope command synchronization; <see langword="null"/> for global sync.</param>
[AuthorizePolicy(Policies.Administrator)]
public record SyncPluginsCommand(UInt64? GuildId = default);
