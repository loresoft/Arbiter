using System.Security.Claims;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Arbiter.Server;

/// <summary>
/// Configuration options for request logging middleware.
/// </summary>
public class RequestLoggingOptions
{
    /// <summary>
    /// The default scope key for user name-based scoping.
    /// </summary>
    public const string DefaultUserNameScopeKey = "UserName";

    /// <summary>
    /// The default scope key used to store and retrieve user identifier information.
    /// </summary>
    public const string DefaultUserIdentifierScopeKey = "UserId";

    /// <summary>
    /// Default activity tag name for the end user name.
    /// </summary>
    public const string DefaultUserNameActivityTagName = "enduser.name";

    /// <summary>
    /// Default activity tag name for the end user identifier.
    /// </summary>
    public const string DefaultUserIdentifierActivityTagName = "enduser.id";

    /// <summary>
    /// The default scope key for the identity provider the user signed in with.
    /// </summary>
    public const string DefaultLoginProviderScopeKey = "LoginProvider";

    /// <summary>
    /// Default activity tag name for the identity provider the end user signed in with.
    /// </summary>
    public const string DefaultLoginProviderActivityTagName = "enduser.login_provider";

    /// <summary>
    /// The default scope key for the methods the user authenticated with.
    /// </summary>
    public const string DefaultAuthenticationMethodScopeKey = "AuthenticationMethod";

    /// <summary>
    /// Default activity tag name for the methods the end user authenticated with.
    /// </summary>
    public const string DefaultAuthenticationMethodActivityTagName = "enduser.authentication_method";

    // JWT subject (sub) and Microsoft Entra object identifier (oid) claim types
    private const string SubjectClaimType = "sub";
    private const string ObjectIdentifierClaimType = "oid";

    // identity provider claim type (idp), and the claim type it is mapped to when inbound claims are mapped
    private const string IdentityProviderClaimType = "idp";
    private const string MappedIdentityProviderClaimType = "http://schemas.microsoft.com/identity/claims/identityprovider";

    // authentication method references claim type (amr, RFC 8176), mapped to ClaimTypes.AuthenticationMethod when inbound claims are mapped
    private const string AuthenticationMethodReferencesClaimType = "amr";


    /// <summary>
    /// Gets or sets when to include the request body in the logs.
    /// </summary>
    /// <value>
    /// <see cref="RequestBodyLogging.Always"/> to include the request body for every request,
    /// <see cref="RequestBodyLogging.OnError"/> to include it only for failed requests, or
    /// <see cref="RequestBodyLogging.Never"/> to not include it. Default is <see cref="RequestBodyLogging.Never"/>.
    /// </value>
    /// <remarks>
    /// <para>
    /// Enabling request body logging may have a performance impact, especially for large payloads
    /// or high-traffic applications. Use <see cref="RequestBodyMaxSize"/> to limit the size of
    /// logged request bodies and <see cref="RequestBodyMimeTypes"/> to filter which content types are logged.
    /// </para>
    /// <para>
    /// Request bodies can contain sensitive data (for example credentials, tokens, or personal data),
    /// so enable this setting only when appropriate for your security and compliance requirements.
    /// Use <see cref="RequestBodyRedactor"/> to remove sensitive values before the body is logged.
    /// </para>
    /// <para>
    /// The request body is buffered as the application reads it and is read for logging after the response
    /// status code is known, so with <see cref="RequestBodyLogging.OnError"/> the body of a successful request
    /// is never read for logging.
    /// </para>
    /// </remarks>
    public RequestBodyLogging IncludeRequestBody { get; set; } = RequestBodyLogging.Never;

    /// <summary>
    /// Gets or sets a function that redacts sensitive values from the request body before it is logged.
    /// </summary>
    /// <value>
    /// A function that receives the current <see cref="HttpContext"/> and the request body, and returns the body to
    /// log, or <see langword="null"/> to log the request without its body. The default is <see langword="null"/>,
    /// which logs the request body as it was sent.
    /// </value>
    /// <remarks>
    /// The function is called after the request completes, and only when the request body is included in the log.
    /// If the function throws, a warning is logged and the request is logged without its body.
    /// </remarks>
    /// <example>
    /// <code>
    /// options.RequestBodyRedactor = (context, body) =>
    ///     context.Request.Path.StartsWithSegments("/api/login") ? null : body;
    /// </code>
    /// </example>
    public Func<HttpContext, string, string?>? RequestBodyRedactor { get; set; }

    /// <summary>
    /// Gets or sets the set of MIME types for which the request body should be logged.
    /// </summary>
    /// <value>
    /// A set of MIME type strings. Default includes "application/json", "application/xml", and "text/xml".
    /// </value>
    /// <remarks>
    /// The comparison is case-insensitive. Only request bodies with MIME types in this set will be logged
    /// when <see cref="IncludeRequestBody"/> is not <see cref="RequestBodyLogging.Never"/>.
    /// </remarks>
    public ISet<string> RequestBodyMimeTypes { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/json",
        "application/xml",
        "text/xml",
    };

    /// <summary>
    /// Gets or sets the maximum size (in bytes) of the request body to log.
    /// </summary>
    /// <value>
    /// The maximum size in bytes. Default is 10,240 bytes (10 KB).
    /// </value>
    /// <remarks>
    /// Request bodies larger than this size will not be logged.
    /// </remarks>
    public int RequestBodyMaxSize { get; set; } = 10 * 1024; // 10 KB

    /// <summary>
    /// Gets or sets the log level for request logging.
    /// </summary>
    /// <value>
    /// The log level to use. Default is <see cref="LogLevel.Information"/>.
    /// </value>
    public LogLevel LogLevel { get; set; } = LogLevel.Information;

    /// <summary>
    /// Gets or sets the list of request paths to ignore for logging.
    /// </summary>
    /// <remarks>
    /// Supports glob patterns for flexible path matching (e.g., "/health", "/api/*/status", "**.svg").
    /// </remarks>
    public IList<string>? IgnorePaths { get; set; }


    /// <summary>
    /// Gets or sets the user name claim configuration for logging scopes and activity tags.
    /// </summary>
    public ClaimLoggingType UserNameClaim { get; set; } = new(
        [ClaimTypes.Name, ClaimTypes.Upn, ClaimTypes.Email, ClaimTypes.NameIdentifier],
        DefaultUserNameScopeKey,
        DefaultUserNameActivityTagName);

    /// <summary>
    /// Gets or sets the user identifier claim configuration for logging scopes and activity tags.
    /// </summary>
    public ClaimLoggingType UserIdentifierClaim { get; set; } = new(
        [ClaimTypes.NameIdentifier, SubjectClaimType, ObjectIdentifierClaimType],
        DefaultUserIdentifierScopeKey,
        DefaultUserIdentifierActivityTagName);

    /// <summary>
    /// Gets or sets the login provider claim configuration for logging scopes and activity tags.
    /// </summary>
    /// <value>
    /// The login provider claim configuration, or <see langword="null"/> to not log the login provider. The default
    /// reads the first of the <c>idp</c> claim and its mapped
    /// <c>http://schemas.microsoft.com/identity/claims/identityprovider</c> claim type.
    /// </value>
    /// <remarks>The value is only logged for an authenticated user that has one of the claims.</remarks>
    public ClaimLoggingType? LoginProviderClaim { get; set; } = new(
        [IdentityProviderClaimType, MappedIdentityProviderClaimType],
        DefaultLoginProviderScopeKey,
        DefaultLoginProviderActivityTagName);

    /// <summary>
    /// Gets or sets the authentication method claim configuration for logging scopes and activity tags.
    /// </summary>
    /// <value>
    /// The authentication method claim configuration, or <see langword="null"/> to not log how the user authenticated.
    /// The default writes every value of the <see cref="ClaimTypes.AuthenticationMethod"/> and <c>amr</c> claims,
    /// joined by a comma, such as <c>pwd,mfa</c>.
    /// </value>
    /// <remarks>
    /// <para>
    /// Tokens carry the authentication methods in the multi-valued <c>amr</c> claim (RFC 8176), which is mapped to
    /// <see cref="ClaimTypes.AuthenticationMethod"/> when inbound claims are mapped. For an ASP.NET Core Identity
    /// external login, <see cref="ClaimTypes.AuthenticationMethod"/> holds the external provider name instead, such as
    /// <c>Google</c>, next to <c>amr</c> <c>mfa</c> after two-factor sign in.
    /// </para>
    /// <para>The value is only logged for an authenticated user that has one of the claims.</para>
    /// </remarks>
    public ClaimLoggingType? AuthenticationMethodClaim { get; set; } = new(
        [ClaimTypes.AuthenticationMethod, AuthenticationMethodReferencesClaimType],
        DefaultAuthenticationMethodScopeKey,
        DefaultAuthenticationMethodActivityTagName)
    {
        IncludeAllValues = true,
    };

    /// <summary>
    /// Gets the list of additional claims to include in logging scopes and activity tags.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An additional claim with the same scope key as <see cref="LoginProviderClaim"/>,
    /// <see cref="AuthenticationMethodClaim"/> or an earlier additional claim replaces that value when the user has the claim.
    /// </para>
    /// <para>
    /// Personal data, such as the email address, is not logged by default; include it here only when your logging and
    /// tracing backends are allowed to store it.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// options.IncludeClaim([ClaimTypes.Email, "email"], "UserEmail", "user.email");
    /// </code>
    /// </example>
    public IList<ClaimLoggingType> AdditionalClaims { get; } = [];


    /// <summary>
    /// Adds a request path to ignore for logging.
    /// </summary>
    /// <param name="globPattern">The path or glob pattern to ignore (e.g., "/health", "/api/*/status", "**.svg").</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    public RequestLoggingOptions IgnorePath(string globPattern)
    {
        IgnorePaths ??= [];
        IgnorePaths.Add(globPattern);

        return this;
    }


    /// <summary>
    /// Configures the user name claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimTypes">The ordered claim types to read from the current user.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    public RequestLoggingOptions ConfigureUserName(
        IEnumerable<string> claimTypes,
        string scopeKey = DefaultUserNameScopeKey,
        string? activityTagName = DefaultUserNameActivityTagName)
    {
        UserNameClaim = new ClaimLoggingType(claimTypes, scopeKey, activityTagName);

        return this;
    }

    /// <summary>
    /// Configures the user identifier claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimTypes">The ordered claim types to read from the current user.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    public RequestLoggingOptions ConfigureUserIdentifier(
        IEnumerable<string> claimTypes,
        string scopeKey = DefaultUserIdentifierScopeKey,
        string? activityTagName = DefaultUserIdentifierActivityTagName)
    {
        UserIdentifierClaim = new ClaimLoggingType(claimTypes, scopeKey, activityTagName);

        return this;
    }

    /// <summary>
    /// Configures the login provider claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimTypes">The ordered claim types to read from the current user.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    /// <remarks>Set <see cref="LoginProviderClaim"/> to <see langword="null"/> to not log the login provider.</remarks>
    public RequestLoggingOptions ConfigureLoginProvider(
        IEnumerable<string> claimTypes,
        string scopeKey = DefaultLoginProviderScopeKey,
        string? activityTagName = DefaultLoginProviderActivityTagName)
    {
        LoginProviderClaim = new ClaimLoggingType(claimTypes, scopeKey, activityTagName);

        return this;
    }

    /// <summary>
    /// Configures the authentication method claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimTypes">The claim types to read from the current user; every distinct value is written, joined by a comma.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    /// <remarks>Set <see cref="AuthenticationMethodClaim"/> to <see langword="null"/> to not log how the user authenticated.</remarks>
    public RequestLoggingOptions ConfigureAuthenticationMethod(
        IEnumerable<string> claimTypes,
        string scopeKey = DefaultAuthenticationMethodScopeKey,
        string? activityTagName = DefaultAuthenticationMethodActivityTagName)
    {
        AuthenticationMethodClaim = new ClaimLoggingType(claimTypes, scopeKey, activityTagName) { IncludeAllValues = true };

        return this;
    }

    /// <summary>
    /// Adds a claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimType">The claim type to read from the current user.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    public RequestLoggingOptions IncludeClaim(
        string claimType,
        string scopeKey,
        string? activityTagName = null)
    {
        AdditionalClaims.Add(new ClaimLoggingType(claimType, scopeKey, activityTagName));

        return this;
    }

    /// <summary>
    /// Adds a claim to include in logging scopes and activity tags.
    /// </summary>
    /// <param name="claimTypes">The ordered claim types to read from the current user.</param>
    /// <param name="scopeKey">The logging scope key to write.</param>
    /// <param name="activityTagName">The optional activity tag name to write.</param>
    /// <returns>The current <see cref="RequestLoggingOptions"/> instance for method chaining.</returns>
    public RequestLoggingOptions IncludeClaim(
        IEnumerable<string> claimTypes,
        string scopeKey,
        string? activityTagName = null)
    {
        AdditionalClaims.Add(new ClaimLoggingType(claimTypes, scopeKey, activityTagName));

        return this;
    }
}
