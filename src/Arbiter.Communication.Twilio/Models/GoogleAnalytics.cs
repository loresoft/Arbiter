using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the Google Analytics tracking setting of a SendGrid email.
/// </summary>
public class GoogleAnalytics : MailSetting
{
    /// <summary>
    /// Gets or sets the name of the referrer source, such as Google or SomeDomain.com.
    /// </summary>
    [JsonPropertyName("utm_source")]
    public string? UtmSource { get; set; }

    /// <summary>
    /// Gets or sets the name of the marketing medium, such as Email.
    /// </summary>
    [JsonPropertyName("utm_medium")]
    public string? UtmMedium { get; set; }

    /// <summary>
    /// Gets or sets the paid keywords.
    /// </summary>
    [JsonPropertyName("utm_term")]
    public string? UtmTerm { get; set; }

    /// <summary>
    /// Gets or sets the content used to differentiate the email from similar content.
    /// </summary>
    [JsonPropertyName("utm_content")]
    public string? UtmContent { get; set; }

    /// <summary>
    /// Gets or sets the name of the campaign.
    /// </summary>
    [JsonPropertyName("utm_campaign")]
    public string? UtmCampaign { get; set; }
}
