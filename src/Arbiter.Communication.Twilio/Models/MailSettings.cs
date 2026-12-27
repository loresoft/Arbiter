using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the settings that determine how a SendGrid email is handled.
/// </summary>
public class MailSettings
{
    /// <summary>
    /// Gets or sets whether the email is sent regardless of the recipient's unsubscribe groups and suppressions.
    /// Cannot be combined with the other bypass settings.
    /// </summary>
    [JsonPropertyName("bypass_list_management")]
    public MailSetting? BypassListManagement { get; set; }

    /// <summary>
    /// Gets or sets whether the email bypasses the spam report list.
    /// </summary>
    [JsonPropertyName("bypass_spam_management")]
    public MailSetting? BypassSpamManagement { get; set; }

    /// <summary>
    /// Gets or sets whether the email bypasses the bounce list.
    /// </summary>
    [JsonPropertyName("bypass_bounce_management")]
    public MailSetting? BypassBounceManagement { get; set; }

    /// <summary>
    /// Gets or sets whether the email bypasses the global unsubscribe list.
    /// </summary>
    [JsonPropertyName("bypass_unsubscribe_management")]
    public MailSetting? BypassUnsubscribeManagement { get; set; }

    /// <summary>
    /// Gets or sets the default footer added to the email.
    /// </summary>
    [JsonPropertyName("footer")]
    public Footer? Footer { get; set; }

    /// <summary>
    /// Gets or sets whether the request is validated without sending the email.
    /// </summary>
    [JsonPropertyName("sandbox_mode")]
    public MailSetting? SandboxMode { get; set; }
}
