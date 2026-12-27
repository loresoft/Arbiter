using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents a file attached to an email for the SendGrid mail send API.
/// </summary>
public class Attachment
{
    /// <summary>
    /// The disposition of an attachment that is displayed within the body of the email.
    /// </summary>
    public const string InlineDisposition = "inline";

    /// <summary>
    /// The disposition of an attachment that is downloaded by the recipient.
    /// </summary>
    public const string AttachmentDisposition = "attachment";

    /// <summary>
    /// Gets or sets the Base64 encoded content of the attachment.
    /// </summary>
    [JsonPropertyName("content")]
    public required string Content { get; set; }

    /// <summary>
    /// Gets or sets the MIME type of the attachment.
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>
    /// Gets or sets the file name of the attachment.
    /// </summary>
    [JsonPropertyName("filename")]
    public required string Filename { get; set; }

    /// <summary>
    /// Gets or sets the content disposition of the attachment, <see cref="InlineDisposition"/> or <see cref="AttachmentDisposition"/>.
    /// </summary>
    [JsonPropertyName("disposition")]
    public string? Disposition { get; set; }

    /// <summary>
    /// Gets or sets the content ID of an <see cref="InlineDisposition"/> attachment, referenced in the HTML body with <c>cid:</c>.
    /// </summary>
    [JsonPropertyName("content_id")]
    public string? ContentId { get; set; }
}
