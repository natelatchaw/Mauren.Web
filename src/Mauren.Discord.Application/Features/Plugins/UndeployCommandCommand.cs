using System;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Command to undeploy a single command from Discord REST and optionally disable it locally.
/// </summary>
/// <param name="Command">The metadata identifying the command to undeploy.</param>
/// <param name="GuildId">The target guild identifier, or <see langword="null"/> for global scope.</param>
/// <param name="DisableLocally">Whether to mark the command as disabled locally after deletion.</param>
[AuthorizePolicy(Policies.Administrator)]
public record UndeployCommandCommand(CommandMetadata Command, UInt64? GuildId, Boolean DisableLocally);