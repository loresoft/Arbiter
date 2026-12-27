using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the click tracking setting of a SendGrid email.
/// </summary>
public class ClickTracking : MailSetting
{
    /// <summary>
    /// Gets or sets a value indicating whether links in the plain text content are tracked.
    /// </summary>
    [JsonPropertyName("enable_text")]
    public bool? EnableText { get; set; }
}
