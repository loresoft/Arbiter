namespace Arbiter.Server;

/// <summary>
/// Represents claim-related endpoint output including headers and claims.
/// </summary>
public sealed class ClaimResult
{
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

}
