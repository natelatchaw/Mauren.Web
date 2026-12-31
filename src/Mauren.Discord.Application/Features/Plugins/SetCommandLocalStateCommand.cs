using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Command to enable or disable a Discord command locally in <c>commands.json</c>.
/// </summary>
/// <param name="Key">The canonical command state key.</param>
/// <param name="IsDisabled">Whether the command should be disabled locally.</param>
/// <param name="Reason">An optional administrative reason for disabling the command.</param>
[AuthorizePolicy(Policies.Administrator)]
public record SetCommandLocalStateCommand(String Key, Boolean IsDisabled, String? Reason);