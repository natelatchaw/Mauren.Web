using System;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Plugins;

/// <summary>
/// Represents a command to update the location of the plugin directory.
/// </summary>
/// 
/// <param name="NewLocation">
/// The new location of the plugin directory.
/// </param>
[AuthorizePolicy(Policies.Administrator)]
public record UpdateLocationCommand(String NewLocation);
