using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the error response body returned by the Twilio API.
/// </summary>
public class TwilioErrorResponse
{
    /// <summary>
    /// Gets or sets the Twilio error code.
    /// </summary>
    [JsonPropertyName("code")]
    public int? Code { get; set; }

    /// <summary>
    /// Gets or sets the error message.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    /// <summary>
    /// Gets or sets the URL of the documentation for the error <see cref="Code"/>.
    /// </summary>
    [JsonPropertyName("more_info")]
    public string? MoreInfo { get; set; }

    /// <summary>
    /// Gets or sets the HTTP status code of the error.
    /// </summary>
    [JsonPropertyName("status")]
    public int? Status { get; set; }
}
