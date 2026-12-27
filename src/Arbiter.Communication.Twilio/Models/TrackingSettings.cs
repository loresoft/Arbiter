using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the settings that determine how recipient interaction with a SendGrid email is tracked.
/// </summary>
public class TrackingSettings
{
    /// <summary>
    /// Gets or sets whether clicks on links in the email are tracked.
    /// </summary>
    [JsonPropertyName("click_tracking")]
    public ClickTracking? ClickTracking { get; set; }

    /// <summary>
    /// Gets or sets whether opens of the email are tracked.
    /// </summary>
    [JsonPropertyName("open_tracking")]
    public OpenTracking? OpenTracking { get; set; }

    /// <summary>
    /// Gets or sets whether a subscription management link is added to the email.
    /// </summary>
    [JsonPropertyName("subscription_tracking")]
    public SubscriptionTracking? SubscriptionTracking { get; set; }

    /// <summary>
    /// Gets or sets the Google Analytics tracking parameters added to links in the email.
    /// </summary>
    [JsonPropertyName("ganalytics")]
    public GoogleAnalytics? GoogleAnalytics { get; set; }
}
