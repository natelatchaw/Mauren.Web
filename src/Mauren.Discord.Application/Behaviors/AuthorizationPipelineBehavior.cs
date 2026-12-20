using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Application.Abstractions.Messaging;

namespace Mauren.Discord.Application.Behaviors;

internal sealed class AuthorizationPipelineBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : notnull
{
    private static readonly String[] RequiredPolicies = typeof(TRequest)
        .GetCustomAttributes<AuthorizePolicyAttribute>(inherit: true)
        .Select(authorizePolicyAttribute => authorizePolicyAttribute.Policy)
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    
    private readonly IRequestAuthorizer _requestAuthorizer;

    public AuthorizationPipelineBehavior(IRequestAuthorizer requestAuthorizer)
    {
        _requestAuthorizer = requestAuthorizer;
    }

    async ValueTask<TResult> IPipelineBehavior<TRequest, TResult>.HandleAsync(TRequest request,
        RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        if (RequiredPolicies.Length == 0)
        {
            return await next();
        }

        foreach (String requiredPolicy in RequiredPolicies)
        {
            Boolean isAuthorized = await _requestAuthorizer.AuthorizeAsync(requiredPolicy, cancellationToken);
            if (!isAuthorized)
            {
                return CreateUnauthorizedResult();
            }
        }
        
        return await next();
    }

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