using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the recipients and metadata of one email in a SendGrid mail send request.
/// </summary>
public class Personalization
{
    /// <summary>
    /// Gets or sets the sender of this email, overriding <see cref="MailSendRequest.From"/>.
    /// </summary>
    [JsonPropertyName("from")]
    public EmailAddress? From { get; set; }

    /// <summary>
    /// Gets or sets the primary recipients. At least one recipient is required.
    /// </summary>
    [JsonPropertyName("to")]
    public IList<EmailAddress> To { get; set; } = [];

    /// <summary>
    /// Gets or sets the carbon copy recipients.
    /// </summary>
    [JsonPropertyName("cc")]
    public IList<EmailAddress>? Cc { get; set; }

    /// <summary>
    /// Gets or sets the blind carbon copy recipients.
    /// </summary>
    [JsonPropertyName("bcc")]
    public IList<EmailAddress>? Bcc { get; set; }

    /// <summary>
    /// Gets or sets the subject of this email, overriding <see cref="MailSendRequest.Subject"/>.
    /// </summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; set; }

    /// <summary>
    /// Gets or sets the headers of this email.
    /// </summary>
    [JsonPropertyName("headers")]
    public IDictionary<string, string>? Headers { get; set; }

    /// <summary>
    /// Gets or sets the substitutions applied to the text and HTML content of legacy templates.
    /// </summary>
    [JsonPropertyName("substitutions")]
    public IDictionary<string, string>? Substitutions { get; set; }

    /// <summary>
    /// Gets or sets the data applied to a dynamic template set with <see cref="MailSendRequest.TemplateId"/>.
    /// </summary>
    [JsonPropertyName("dynamic_template_data")]
    public JsonObject? DynamicTemplateData { get; set; }

    /// <summary>
    /// Gets or sets the custom arguments of this email, included in event webhook data.
    /// </summary>
    [JsonPropertyName("custom_args")]
    public IDictionary<string, string>? CustomArgs { get; set; }

    /// <summary>
    /// Gets or sets the Unix timestamp of when this email should be sent, no more than 72 hours in advance.
    /// </summary>
    [JsonPropertyName("send_at")]
    public long? SendAt { get; set; }
}
