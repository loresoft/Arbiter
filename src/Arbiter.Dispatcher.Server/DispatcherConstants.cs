using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;

using Arbiter.CommandQuery;

#if DISPATCHER_CLIENT
namespace Arbiter.Dispatcher.Client;
#else
namespace Arbiter.Dispatcher.Server;
#endif

/// <summary>
/// Defines constants used by the dispatcher message system.
/// </summary>
public static class DispatcherConstants
{
    /// <summary>
    /// The HTTP header name for the message request type.
    /// </summary>
    public const string RequestTypeHeader = "X-Message-Request-Type";

    /// <summary>
    /// The HTTP header name for the message response type.
    /// </summary>
    public const string ResponseTypeHeader = "X-Message-Response-Type";

    /// <summary>
    /// The HTTP header name the client sends the version of the application it is running in.
    /// </summary>
    /// <remarks>
    /// The value is <see cref="Arbiter.CommandQuery.Options.EnvironmentOptions.ApplicationVersion"/> of the client.
    /// </remarks>
    public const string ClientVersionHeader = "X-Client-Version";

    /// <summary>
    /// The HTTP header name the server returns the version of the application it is running in.
    /// </summary>
    /// <remarks>
    /// The value is <see cref="Arbiter.CommandQuery.Options.EnvironmentOptions.ApplicationVersion"/> of the server. It is
    /// returned on every dispatcher response, including error responses.
    /// </remarks>
    public const string ServerVersionHeader = "X-Server-Version";

    /// <summary>
    /// The HTTP header name the client sends to mark the request as a script request, not a browser navigation.
    /// </summary>
    /// <remarks>
    /// With the value <see cref="RequestedWithValue"/>, cookie authentication returns 401 (Unauthorized) or 403 (Forbidden)
    /// instead of redirecting to the login or access denied page, which the client would follow and read as a response.
    /// </remarks>
    public const string RequestedWithHeader = "X-Requested-With";

    /// <summary>
    /// The value of <see cref="RequestedWithHeader"/> that marks the request as a script request.
    /// </summary>
    public const string RequestedWithValue = "XMLHttpRequest";

    /// <summary>
    /// The endpoint path for sending dispatcher messages.
    /// </summary>
    public const string DispatcherEndpoint = "/api/dispatcher/send";

    /// <summary>
    /// The media type header value for MessagePack content.
    /// </summary>
    public static readonly MediaTypeHeaderValue MessagePackMediaTypeHeader = new(MessagePackDefaults.MessagePackContentType);

    /// <summary>
    /// The maximum length of a version sent in <see cref="ClientVersionHeader"/> or <see cref="ServerVersionHeader"/>.
    /// </summary>
    internal const int MaxVersionLength = 128;

    /// <summary>
    /// Determines whether a version can be sent in <see cref="ClientVersionHeader"/> or <see cref="ServerVersionHeader"/>.
    /// </summary>
    /// <param name="version">The version to check.</param>
    /// <returns>
    /// <see langword="true"/> when the version is not empty, is at most <see cref="MaxVersionLength"/> characters and contains
    /// only printable ASCII characters; otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    /// Kestrel and the browser fetch API reject header values with control or non-ASCII characters, which would fail the
    /// request, so a version that cannot be sent safely is not sent at all.
    /// </remarks>
    internal static bool IsValidVersion([NotNullWhen(true)] string? version)
    {
        if (string.IsNullOrEmpty(version) || version.Length > MaxVersionLength)
            return false;

        foreach (var c in version)
        {
            if (c is < ' ' or > '~')
                return false;
        }

        return true;
    }
}
