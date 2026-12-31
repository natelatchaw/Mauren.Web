using System;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions.Modules;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Command to deploy a single loaded top-level command or slash group to Discord.
/// </summary>
/// <param name="Command">The metadata identifying the command to deploy.</param>
/// <param name="GuildId">The target guild identifier, or <see langword="null"/> to deploy globally.</param>
[AuthorizePolicy(Policies.Administrator)]
public record DeployCommandCommand(CommandMetadata Command, UInt64? GuildId);