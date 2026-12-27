using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents a Twilio message resource returned by the create message request.
/// </summary>
public class MessageResource
{
    /// <summary>
    /// Gets or sets the unique identifier of the message, starting with <c>SM</c> or <c>MM</c>.
    /// </summary>
    [JsonPropertyName("sid")]
    public string? Sid { get; set; }

    /// <summary>
    /// Gets or sets the SID of the account that created the message.
    /// </summary>
    [JsonPropertyName("account_sid")]
    public string? AccountSid { get; set; }

    /// <summary>
    /// Gets or sets the SID of the Messaging Service used to send the message, when applicable.
    /// </summary>
    [JsonPropertyName("messaging_service_sid")]
    public string? MessagingServiceSid { get; set; }

    /// <summary>
    /// Gets or sets the recipient's phone number.
    /// </summary>
    [JsonPropertyName("to")]
    public string? To { get; set; }

    /// <summary>
    /// Gets or sets the sender's phone number, alphanumeric sender ID or short code.
    /// </summary>
    [JsonPropertyName("from")]
    public string? From { get; set; }

    /// <summary>
    /// Gets or sets the text content of the message.
    /// </summary>
    [JsonPropertyName("body")]
    public string? Body { get; set; }

    /// <summary>
    /// Gets or sets the status of the message, such as <c>accepted</c>, <c>queued</c>, <c>sent</c> or <c>failed</c>.
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Gets or sets the direction of the message, such as <c>outbound-api</c>.
    /// </summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; set; }

    /// <summary>
    /// Gets or sets the number of segments of the message, as a string.
    /// </summary>
    [JsonPropertyName("num_segments")]
    public string? NumSegments { get; set; }

    /// <summary>
    /// Gets or sets the amount billed for the message, as a string.
    /// </summary>
    [JsonPropertyName("price")]
    public string? Price { get; set; }

    /// <summary>
    /// Gets or sets the currency of the <see cref="Price"/>, in ISO 4217 format.
    /// </summary>
    [JsonPropertyName("price_unit")]
    public string? PriceUnit { get; set; }

    /// <summary>
    /// Gets or sets the error code of a failed or undelivered message.
    /// </summary>
    [JsonPropertyName("error_code")]
    public int? ErrorCode { get; set; }

    /// <summary>
    /// Gets or sets the description of the <see cref="ErrorCode"/>.
    /// </summary>
    [JsonPropertyName("error_message")]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the date and time the message was created, in RFC 2822 format.
    /// </summary>
    [JsonPropertyName("date_created")]
    public string? DateCreated { get; set; }

    /// <summary>
    /// Gets or sets the date and time the message was last updated, in RFC 2822 format.
    /// </summary>
    [JsonPropertyName("date_updated")]
    public string? DateUpdated { get; set; }

    /// <summary>
    /// Gets or sets the date and time the message was sent, in RFC 2822 format.
    /// </summary>
    [JsonPropertyName("date_sent")]
    public string? DateSent { get; set; }

    /// <summary>
    /// Gets or sets the URI of the message resource, relative to the API base address.
    /// </summary>
    [JsonPropertyName("uri")]
    public string? Uri { get; set; }
}
