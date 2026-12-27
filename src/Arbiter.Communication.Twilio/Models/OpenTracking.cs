using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the open tracking setting of a SendGrid email.
/// </summary>
public class OpenTracking : MailSetting
{
    /// <summary>
    /// Gets or sets the tag in the email body replaced by the open tracking pixel.
    /// </summary>
    [JsonPropertyName("substitution_tag")]
    public string? SubstitutionTag { get; set; }
}
