using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents a SendGrid mail setting that can be enabled or disabled.
/// </summary>
public class MailSetting
{
    /// <summary>
    /// Gets or sets a value indicating whether the setting is enabled.
    /// </summary>
    [JsonPropertyName("enable")]
    public bool Enable { get; set; }
}
