namespace Arbiter.Server;

/// <summary>
/// Represents claim-related endpoint output including headers and claims.
/// </summary>
public sealed class ClaimResult
{
    /// <summary>
    /// Gets or sets the identifier of the current request trace.
    /// </summary>
    public string? TraceId { get; set; }

    /// <summary>
    /// Gets or sets the scheme of the current request (e.g. http or https).
    /// </summary>
    public string? Scheme { get; set; }

    /// <summary>
    /// Gets or sets the host of the current request.
    /// </summary>
    public string? Host { get; set; }

    /// <summary>
    /// Gets or sets the name of the authenticated user.
    /// </summary>
    public string? UserName { get; set; }

    /// <summary>
    /// Gets or sets the type of authentication used to authenticate the current user.
    /// </summary>
    public string? AuthenticationType { get; set; }

    /// <summary>
    /// Gets or sets the request headers.
    /// </summary>
    public IList<RequestValue>? Headers { get; set; }

    /// <summary>
    /// Gets or sets the request cookies.
    /// </summary>
    public IList<RequestValue>? Cookies { get; set; }

    /// <summary>
    /// Gets or sets the resolved claims.
    /// </summary>
    public IList<ClaimType>? Claims { get; set; }

    /// <summary>
    /// Gets or sets the IP address of the remote client that made the request.
    /// </summary>
    public string? RemoteIpAddress { get; set; }

    /// <summary>
    /// Gets or sets the port of the remote client that made the request.
    /// </summary>
    public int RemotePort { get; set; }

    /// <summary>
    /// Gets or sets the local IP address on which the request was received.
    /// </summary>
    public string? LocalIpAddress { get; set; }

    /// <summary>
    /// Gets or sets the local port on which the request was received.
    /// </summary>
    public int LocalPort { get; set; }

}
