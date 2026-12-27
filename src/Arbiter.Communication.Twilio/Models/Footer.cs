using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the default footer added to a SendGrid email.
/// </summary>
public class Footer : MailSetting
{
    /// <summary>
    /// Gets or sets the plain text content of the footer.
    /// </summary>
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the HTML content of the footer.
    /// </summary>
    [JsonPropertyName("html")]
    public string? Html { get; set; }
}
