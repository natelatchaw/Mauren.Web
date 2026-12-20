using System;

namespace Mauren.Discord.Application.Abstractions.Messaging;

/// <summary>
/// Specifies that dispatching the decorated request requires the caller to satisfy
/// the named authorization <see cref="Policy"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, AllowMultiple = true,
    Inherited = true)]
public class AuthorizePolicyAttribute : Attribute
{
    /// <summary>
    /// Gets the name of the authorization policy required to execute the request.
    /// </summary>
    public String Policy { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthorizePolicyAttribute"/> class.
    /// </summary>
    /// <param name="policy">The name of the required authorization policy.</param>
    public AuthorizePolicyAttribute(String policy)
    {
        Policy = policy;
    }
}