using System;
using System.Collections.Generic;
using System.Text;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Features.Connection;

/// <summary>
/// Represents a query to retrieve the current Discord client connection status.
/// </summary>
[AuthorizePolicy(Policies.Administrator)]
public readonly record struct GetConnectionStatusQuery;
