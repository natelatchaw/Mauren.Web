using System;
using System.Collections.Generic;
using System.Text;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Configuration;

/// <summary>
/// Represents a command to change the running state of the Discord bot worker.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public enum SetBotWorkerStatusCommand
{
    /// <summary>
    /// Pauses the Discord bot worker.
    /// </summary>
    Pause,

    /// <summary>
    /// Resumes the Discord bot worker.
    /// </summary>
    Resume,
}
