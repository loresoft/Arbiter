using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the error response body returned by the SendGrid API.
/// </summary>
public class ErrorResponse
{
    /// <summary>
    /// Gets or sets the errors.
    /// </summary>
    [JsonPropertyName("errors")]
    public IList<Error>? Errors { get; set; }

    /// <summary>
    /// Gets or sets the ID of the error, when applicable.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}
