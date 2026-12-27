using System.Collections;
using System.Diagnostics;
using System.Security.Claims;

using Microsoft.Extensions.Logging;

namespace Arbiter.Server;

/// <summary>
/// Provides logging scope creation enriched with user identity claims from <see cref="ClaimsPrincipal"/> for structured
/// logging and distributed tracing correlation.
/// </summary>
/// <remarks>
/// Extracts configured claims from authenticated users and adds them as structured scope properties to
/// the logger and as tags to the current <see cref="Activity"/>. For unauthenticated requests, uses deterministic
/// fallback values to ensure stable logging keys.
/// </remarks>
internal static class ClaimLoggingContext
{
    // Fallback value used when no authenticated identity is available.
    private const string Anonymous = "anonymous";

    /// <summary>
    /// Creates a logging scope enriched with user identity claims and distributed tracing tags.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The user name and identifier are always included so structured logging keys are stable; for unauthenticated users
    /// they are set to "anonymous". The login provider, authentication method and additional claims are included only
    /// when the user has a value for them.
    /// </para>
    /// <para>
    /// A later claim with the same scope key replaces an earlier one, so an additional claim can override any default
    /// claim, including the user name and identifier. Each resolved value is also set as a tag on the current
    /// distributed trace span, using the activity tag name of the claim that supplied it.
    /// </para>
    /// </remarks>
    /// <param name="logger">The logger instance on which to create the scope.</param>
    /// <param name="user">The claims principal representing the current user, or <see langword="null"/> if no user context is available.</param>
    /// <param name="options">Configuration specifying which claims to extract and how to resolve them.</param>
    /// <returns>An <see cref="IDisposable"/> that removes the scope when disposed, or <see langword="null"/> if the logger does
    /// not support scopes.</returns>
    public static IDisposable? BeginScope(
        ILogger logger,
        ClaimsPrincipal? user,
        RequestLoggingOptions options)
    {
        // user name, identifier, login provider and authentication method, plus the additional claims
        var claimValues = new List<ClaimValue>(options.AdditionalClaims.Count + 4);

        if (user?.Identity?.IsAuthenticated == true)
        {
            // The user name and identifier have their own fallback rules, so they are always present.
            var userName = ResolveUserName(user, options.UserNameClaim);
            var userId = ResolveClaimValue(user, options.UserIdentifierClaim) ?? userName;

            AddValue(claimValues, options.UserNameClaim, userName);
            AddValue(claimValues, options.UserIdentifierClaim, userId);

            // The remaining claims are included only when the user has a value for them.
            AddClaimValue(claimValues, user, options.LoginProviderClaim);
            AddClaimValue(claimValues, user, options.AuthenticationMethodClaim);

            foreach (var claim in options.AdditionalClaims)
                AddClaimValue(claimValues, user, claim);
        }
        else
        {
            // If the request is not authenticated, still create deterministic logging values
            // so downstream logs/telemetry have stable keys and do not need null handling.
            AddValue(claimValues, options.UserNameClaim, Anonymous);
            AddValue(claimValues, options.UserIdentifierClaim, Anonymous);
        }

        // Set the tags once duplicate scope keys are resolved, so traces carry the same values as the logging scope.
        foreach (var claimValue in claimValues)
            SetActivityTag(claimValue.ActivityTagName, claimValue.Value);

        return logger.BeginScope(new LoggingScopeState(claimValues));
    }

    private static void AddClaimValue(List<ClaimValue> claimValues, ClaimsPrincipal user, ClaimLoggingType? claim)
    {
        if (claim is null)
            return;

        var value = ResolveClaimValue(user, claim);
        if (value is null)
            return;

        AddValue(claimValues, claim, value);
    }

    private static void AddValue(List<ClaimValue> claimValues, ClaimLoggingType claim, string value)
    {
        var claimValue = new ClaimValue(claim.ScopeKey, claim.ActivityTagName, value);

        // A later claim with the same scope key replaces the earlier value, so scope keys stay unique
        // and an explicitly included claim overrides any default claim.
        for (var i = 0; i < claimValues.Count; i++)
        {
            if (!string.Equals(claimValues[i].ScopeKey, claim.ScopeKey, StringComparison.Ordinal))
                continue;

            claimValues[i] = claimValue;
            return;
        }

        claimValues.Add(claimValue);
    }

    private static string? ResolveClaimValue(ClaimsPrincipal user, ClaimLoggingType claim)
    {
        if (claim.IncludeAllValues)
            return ResolveClaimValues(user, claim);

        // Support multiple claim types (ordered by preference) for interoperability
        // across identity providers that emit different claim names.
        foreach (var claimType in claim.ClaimTypes)
        {
            var value = user.FindFirstValue(claimType);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }

    private static string? ResolveClaimValues(ClaimsPrincipal user, ClaimLoggingType claim)
    {
        // Multi-valued claims, such as amr ["pwd", "mfa"], keep every distinct value so nothing is lost.
        // Values are collected across all claim types, since one sign-in can split them over several
        // (ASP.NET Core Identity writes the external provider and amr "mfa" as separate claim types).
        List<string>? values = null;

        foreach (var claimType in claim.ClaimTypes)
        {
            foreach (var userClaim in user.FindAll(claimType))
            {
                var value = userClaim.Value;
                if (string.IsNullOrWhiteSpace(value))
                    continue;

                values ??= [];
                if (!values.Contains(value, StringComparer.OrdinalIgnoreCase))
                    values.Add(value);
            }
        }

        return values is null ? null : string.Join(',', values);
    }

    private static string ResolveUserName(ClaimsPrincipal user, ClaimLoggingType claim)
    {
        // Identity.Name is the canonical .NET user display/identity name when available.
        var userName = user.Identity?.Name;
        if (!string.IsNullOrWhiteSpace(userName))
            return userName;

        // Fallback to configured claim types; if none exist, use anonymous sentinel.
        return ResolveClaimValue(user, claim) ?? Anonymous;
    }

    private static void SetActivityTag(string? tagName, string value)
    {
        // Allow callers to disable specific tags by leaving the configured tag name empty.
        if (string.IsNullOrWhiteSpace(tagName))
            return;

        // Activity.Current is null when no active trace span exists for this execution path.
        Activity.Current?.SetTag(tagName, value);
    }


    private readonly record struct ClaimValue(string ScopeKey, string? ActivityTagName, string Value);

    // Represents the structured state passed to ILogger.BeginScope(...).
    //
    // Logging providers (including Microsoft.Extensions.Logging implementations) treat scope state that is
    // enumerable key/value pairs as structured scope properties, so each claim is captured as its own property
    // instead of a single formatted string. Wrapping the resolved claim values avoids copying them into a dictionary.
    private sealed class LoggingScopeState(List<ClaimValue> claimValues)
        : IReadOnlyList<KeyValuePair<string, object?>>
    {
        public int Count => claimValues.Count;

        public KeyValuePair<string, object?> this[int index]
        {
            get
            {
                var claimValue = claimValues[index];
                return new KeyValuePair<string, object?>(claimValue.ScopeKey, claimValue.Value);
            }
        }

        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        {
            foreach (var claimValue in claimValues)
                yield return new KeyValuePair<string, object?>(claimValue.ScopeKey, claimValue.Value);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        // Formats the scope for providers that write scopes as text, such as the simple console formatter.
        public override string ToString()
            => string.Join(", ", claimValues.Select(static claimValue => $"{claimValue.ScopeKey}:{claimValue.Value}"));
    }
}
