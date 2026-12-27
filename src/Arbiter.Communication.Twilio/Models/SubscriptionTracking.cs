using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the subscription tracking setting of a SendGrid email, which adds an unsubscribe link.
/// </summary>
public class SubscriptionTracking : MailSetting
{
    /// <summary>
    /// Gets or sets the plain text appended to the email, with <c>&lt;% %&gt;</c> marking the unsubscribe link.
    /// </summary>
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the HTML appended to the email, with <c>&lt;% %&gt;</c> marking the unsubscribe link.
    /// </summary>
    [JsonPropertyName("html")]
    public string? Html { get; set; }

    /// <summary>
    /// Gets or sets the tag in the email body replaced by the unsubscribe URL.
    /// </summary>
    [JsonPropertyName("substitution_tag")]
    public string? SubstitutionTag { get; set; }
}
