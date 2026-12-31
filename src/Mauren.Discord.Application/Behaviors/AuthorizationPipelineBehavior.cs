using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using System;
using Mauren.Discord.Application.Abstractions.Messaging;
using Mauren.Discord.Application.Abstractions;

namespace Mauren.Discord.Application.Behaviors;

/// <summary>
/// Pipeline behavior that enforces <see cref="AuthorizePolicyAttribute"/> policies before invoking a request handler.
/// </summary>
/// <typeparam name="TRequest">The request type being dispatched.</typeparam>
/// <typeparam name="TResult">The result type returned by the request handler.</typeparam>
internal sealed class AuthorizationPipelineBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : notnull
{
    /// <summary>
    /// Distinct authorization policy names declared on <typeparamref name="TRequest"/>.
    /// </summary>
    private static readonly String[] RequiredPolicies = typeof(TRequest)
        .GetCustomAttributes<AuthorizePolicyAttribute>(inherit: true)
        .Select(authorizePolicyAttribute => authorizePolicyAttribute.Policy)
        .Distinct(StringComparer.Ordinal)
        .ToArray();

    /// <summary>
    /// Authorizer used to evaluate each required policy against the current user.
    /// </summary>
    private readonly IRequestAuthorizer _requestAuthorizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthorizationPipelineBehavior{TRequest, TResult}"/> class.
    /// </summary>
    /// <param name="requestAuthorizer">The request authorizer.</param>
    public AuthorizationPipelineBehavior(IRequestAuthorizer requestAuthorizer)
    {
        _requestAuthorizer = requestAuthorizer;
    }

    /// <inheritdoc/>
    async ValueTask<TResult> IPipelineBehavior<TRequest, TResult>.HandleAsync(TRequest request,
        RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        if (RequiredPolicies.Length == 0)
        {
            return await next()
                .ConfigureAwait(false);
        }

        foreach (String requiredPolicy in RequiredPolicies)
        {
            Boolean isAuthorized = await _requestAuthorizer
                .AuthorizeAsync(requiredPolicy, cancellationToken)
                .ConfigureAwait(false);
            if (!isAuthorized)
            {
                return CreateUnauthorizedResult();
            }
        }

        return await next()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an unauthorized <typeparamref name="TResult"/> instance or throws <see cref="UnauthorizedAccessException"/>
    /// when <typeparamref name="TResult"/> is not a <see cref="Result"/> type.
    /// </summary>
    /// <returns>A failed <typeparamref name="TResult"/> representing an authorization failure.</returns>
    private static TResult CreateUnauthorizedResult()
    {
        const String message = "You are not authorized to perform this action.";

        if (typeof(TResult) == typeof(Result))
        {
            Object result = (Object)Result.Failure(message);
            return (TResult)result;
        }

        if (typeof(TResult).IsGenericType && typeof(TResult).GetGenericTypeDefinition() == typeof(Result<>))
        {
            BindingFlags bindingAttr = BindingFlags.Public | BindingFlags.Static;
            Type[] types = [typeof(String)];
            MethodInfo failureMethod = typeof(TResult).GetMethod(nameof(Result<Object>.Failure), bindingAttr, types)!;
            Object? result = failureMethod.Invoke(null, [message])!;
            return (TResult)result;
        }

        throw new UnauthorizedAccessException(message);
    }
}