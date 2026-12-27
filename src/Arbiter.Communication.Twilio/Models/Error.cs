using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents an error returned by the SendGrid API.
/// </summary>
public class Error
{
    /// <summary>
    /// Gets or sets the error message.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    /// <summary>
    /// Gets or sets the field that caused the error, when applicable.
    /// </summary>
    [JsonPropertyName("field")]
    public string? Field { get; set; }

    /// <summary>
    /// Gets or sets the help text or documentation link for the error, when applicable.
    /// </summary>
    [JsonPropertyName("help")]
    public JsonElement? Help { get; set; }
}
