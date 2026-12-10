using System.Collections.Concurrent;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Dispatcher.Server;

/// <summary>
/// Authorizes dispatcher requests by the authorization of the route and the request type.
/// </summary>
/// <remarks>
/// <para>
/// The dispatcher route is marked with <see cref="RouteMetadata"/>, so the ASP.NET Core authorization middleware only
/// authenticates the user, and the request is authorized once the request type is known. The route authorization, such as
/// <c>RequireAuthorization()</c>, and the <see cref="AuthorizationOptions.FallbackPolicy"/> apply to every request type,
/// except types annotated with an <see cref="IAllowAnonymous"/> attribute. Request types add requirements with
/// <see cref="IAuthorizeData"/> and <see cref="IAuthorizationRequirementData"/> attributes.
/// </para>
/// <para>
/// The combined policy is cached per endpoint and request type when the <see cref="IAuthorizationPolicyProvider"/> allows
/// caching, the same as the authorization middleware.
/// </para>
/// </remarks>
internal sealed class DispatcherAuthorization
{
    private readonly ConcurrentDictionary<(Endpoint? Endpoint, Type? RequestType), AuthorizationPolicy?> _policyCache = new();

    /// <summary>
    /// Gets the metadata that marks the dispatcher route, so the authorization middleware only authenticates the user.
    /// </summary>
    public static object RouteMetadata => RouteMarker.Instance;

    /// <summary>
    /// Authorizes the request by the authorization of the route and the request type.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="requestType">The resolved request type, or <see langword="null"/> when the type could not be resolved.</param>
    /// <returns>
    /// <see langword="true"/> when the request is authorized; otherwise <see langword="false"/>, and the response was written
    /// by the <see cref="IAuthorizationMiddlewareResultHandler"/>, such as a challenge or forbid.
    /// </returns>
    public async ValueTask<bool> AuthorizeAsync(HttpContext httpContext, Type? requestType)
    {
        var endpoint = httpContext.GetEndpoint();

        // the type header is client input, attributes do not depend on generic arguments so the definition bounds the cache
        if (requestType is { IsGenericType: true })
            requestType = requestType.GetGenericTypeDefinition();

        var cacheKey = (endpoint, requestType);
        if (!_policyCache.TryGetValue(cacheKey, out var policy))
        {
            var policyProvider = httpContext.RequestServices.GetService<IAuthorizationPolicyProvider>();

            policy = await BuildPolicy(policyProvider, endpoint?.Metadata, requestType).ConfigureAwait(false);

            // same as the authorization middleware, a custom policy provider can return a different policy per request
            if (policyProvider?.AllowsCachingPolicies != false)
                _policyCache.TryAdd(cacheKey, policy);
        }

        // anonymous, or no route, request type or fallback policy
        if (policy is null)
            return true;

        return await EvaluatePolicy(httpContext, policy).ConfigureAwait(false);
    }

    /// <summary>
    /// Combines the authorization of the route and the request type into a policy, the same way the authorization middleware does.
    /// </summary>
    /// <param name="policyProvider">The authorization policy provider, or <see langword="null"/> when authorization services are not registered.</param>
    /// <param name="metadata">The route metadata, or <see langword="null"/> when the request has no endpoint.</param>
    /// <param name="requestType">The request type, or <see langword="null"/> when the type could not be resolved.</param>
    /// <returns>
    /// The combined policy; or <see langword="null"/> when the route or request type allows anonymous access, or there is no
    /// route, request type or fallback policy.
    /// </returns>
    private static async ValueTask<AuthorizationPolicy?> BuildPolicy(
        IAuthorizationPolicyProvider? policyProvider,
        EndpointMetadataCollection? metadata,
        Type? requestType)
    {
        // AllowAnonymous on the route allows every request type
        if (metadata?.GetOrderedMetadata<IAllowAnonymous>().Any(m => m is not RouteMarker) == true)
            return null;

        var attributes = requestType?.GetCustomAttributes(inherit: true) ?? [];
        if (attributes.OfType<IAllowAnonymous>().Any())
            return null;

        IReadOnlyList<IAuthorizeData> authorizeData = [.. metadata?.GetOrderedMetadata<IAuthorizeData>() ?? [], .. attributes.OfType<IAuthorizeData>()];
        IReadOnlyList<AuthorizationPolicy> policies = metadata?.GetOrderedMetadata<AuthorizationPolicy>() ?? [];
        IReadOnlyList<IAuthorizationRequirementData> requirementData = [.. metadata?.GetOrderedMetadata<IAuthorizationRequirementData>() ?? [], .. attributes.OfType<IAuthorizationRequirementData>()];

        if (policyProvider is null)
        {
            // without authorization services there is no fallback policy, only declared authorization needs them
            if (authorizeData.Count == 0 && policies.Count == 0 && requirementData.Count == 0)
                return null;

            throw new InvalidOperationException(
                "The dispatcher request requires authorization, but the authorization services are not registered. Call 'AddAuthorization' on the service collection.");
        }

        var policy = await AuthorizationPolicy
            .CombineAsync(policyProvider, authorizeData, policies)
            .ConfigureAwait(false);

        if (requirementData.Count == 0)
            return policy;

        var requirementBuilder = new AuthorizationPolicyBuilder();
        foreach (var data in requirementData)
            requirementBuilder.AddRequirements([.. data.GetRequirements()]);

        var requirementPolicy = requirementBuilder.Build();

        return policy is null ? requirementPolicy : AuthorizationPolicy.Combine(policy, requirementPolicy);
    }

    /// <summary>
    /// Authenticates and authorizes the user with the policy, the same way the authorization middleware does.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="policy">The policy to evaluate.</param>
    /// <returns>
    /// <see langword="true"/> when the request is authorized; otherwise <see langword="false"/>, and the response was written
    /// by the <see cref="IAuthorizationMiddlewareResultHandler"/>.
    /// </returns>
    private static async ValueTask<bool> EvaluatePolicy(HttpContext httpContext, AuthorizationPolicy policy)
    {
        var services = httpContext.RequestServices;
        var policyEvaluator = services.GetRequiredService<IPolicyEvaluator>();

        var authenticateResult = await policyEvaluator
            .AuthenticateAsync(policy, httpContext)
            .ConfigureAwait(false);

        var authorizeResult = await policyEvaluator
            .AuthorizeAsync(policy, authenticateResult, httpContext, httpContext)
            .ConfigureAwait(false);

        // the result handler writes the challenge or forbid response, and calls next when the request is authorized
        var authorized = false;
        var resultHandler = services.GetRequiredService<IAuthorizationMiddlewareResultHandler>();

        await resultHandler
            .HandleAsync(
                next: _ =>
                {
                    authorized = true;
                    return Task.CompletedTask;
                },
                context: httpContext,
                policy: policy,
                authorizeResult: authorizeResult)
            .ConfigureAwait(false);

        return authorized;
    }

    /// <summary>
    /// Marks the dispatcher route so the authorization middleware only authenticates the user, and the endpoint authorizes
    /// the request once the request type is known.
    /// </summary>
    private sealed class RouteMarker : IAllowAnonymous
    {
        public static readonly RouteMarker Instance = new();
    }
}
