using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the request body of the SendGrid v3 mail send API.
/// </summary>
/// <seealso href="https://www.twilio.com/docs/sendgrid/api-reference/mail-send/mail-send"/>
public class MailSendRequest
{
    /// <summary>
    /// Gets or sets the personalizations, each describing the recipients and metadata of one email. At least one is required.
    /// </summary>
    [JsonPropertyName("personalizations")]
    public IList<Personalization> Personalizations { get; set; } = [];

    /// <summary>
    /// Gets or sets the sender of the email, which must be a verified sender in the SendGrid account.
    /// </summary>
    [JsonPropertyName("from")]
    public required EmailAddress From { get; set; }

    /// <summary>
    /// Gets or sets the reply-to address. Cannot be combined with <see cref="ReplyToList"/>.
    /// </summary>
    [JsonPropertyName("reply_to")]
    public EmailAddress? ReplyTo { get; set; }

    /// <summary>
    /// Gets or sets the reply-to addresses. Cannot be combined with <see cref="ReplyTo"/>.
    /// </summary>
    [JsonPropertyName("reply_to_list")]
    public IList<EmailAddress>? ReplyToList { get; set; }

    /// <summary>
    /// Gets or sets the default subject of the email.
    /// </summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; set; }

    /// <summary>
    /// Gets or sets the body content of the email. Required unless <see cref="TemplateId"/> is set.
    /// </summary>
    [JsonPropertyName("content")]
    public IList<Content>? Content { get; set; }

    /// <summary>
    /// Gets or sets the files attached to the email.
    /// </summary>
    [JsonPropertyName("attachments")]
    public IList<Attachment>? Attachments { get; set; }

    /// <summary>
    /// Gets or sets the ID of the SendGrid template used for the email.
    /// </summary>
    [JsonPropertyName("template_id")]
    public string? TemplateId { get; set; }

    /// <summary>
    /// Gets or sets the default headers of the email.
    /// </summary>
    [JsonPropertyName("headers")]
    public IDictionary<string, string>? Headers { get; set; }

    /// <summary>
    /// Gets or sets the categories used to group email statistics, up to 10.
    /// </summary>
    [JsonPropertyName("categories")]
    public IList<string>? Categories { get; set; }

    /// <summary>
    /// Gets or sets the default custom arguments of the email, included in event webhook data.
    /// </summary>
    [JsonPropertyName("custom_args")]
    public IDictionary<string, string>? CustomArgs { get; set; }

    /// <summary>
    /// Gets or sets the Unix timestamp of when the email should be sent, no more than 72 hours in advance.
    /// </summary>
    [JsonPropertyName("send_at")]
    public long? SendAt { get; set; }

    /// <summary>
    /// Gets or sets the ID of the batch the email belongs to, used to cancel or pause scheduled sends.
    /// </summary>
    [JsonPropertyName("batch_id")]
    public string? BatchId { get; set; }

    /// <summary>
    /// Gets or sets the unsubscribe group settings of the email.
    /// </summary>
    [JsonPropertyName("asm")]
    public Asm? Asm { get; set; }

    /// <summary>
    /// Gets or sets the name of the IP pool the email is sent from.
    /// </summary>
    [JsonPropertyName("ip_pool_name")]
    public string? IpPoolName { get; set; }

    /// <summary>
    /// Gets or sets the settings that determine how the email is handled.
    /// </summary>
    [JsonPropertyName("mail_settings")]
    public MailSettings? MailSettings { get; set; }

    /// <summary>
    /// Gets or sets the settings that determine how recipient interaction with the email is tracked.
    /// </summary>
    [JsonPropertyName("tracking_settings")]
    public TrackingSettings? TrackingSettings { get; set; }
}
