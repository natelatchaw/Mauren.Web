using System;
using System.Collections.Generic;
using System.Text;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Configuration;

/// <summary>
/// Represents a query to retrieve the running status of the Discord bot worker.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public record GetBotWorkerStatusQuery;
