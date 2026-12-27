using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the body content of an email for the SendGrid mail send API.
/// </summary>
/// <remarks>
/// SendGrid requires <see cref="PlainTextType"/> content to be listed before <see cref="HtmlType"/> content.
/// </remarks>
public class Content
{
    /// <summary>
    /// The MIME type of plain text content.
    /// </summary>
    public const string PlainTextType = "text/plain";

    /// <summary>
    /// The MIME type of HTML content.
    /// </summary>
    public const string HtmlType = "text/html";

    /// <summary>
    /// Initializes a new instance of the <see cref="Content"/> class.
    /// </summary>
    public Content()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Content"/> class.
    /// </summary>
    /// <param name="type">The MIME type of the content, such as <see cref="PlainTextType"/> or <see cref="HtmlType"/>.</param>
    /// <param name="value">The content value.</param>
    [SetsRequiredMembers]
    public Content(string type, string value)
    {
        Type = type;
        Value = value;
    }

    /// <summary>
    /// Gets or sets the MIME type of the content, such as <see cref="PlainTextType"/> or <see cref="HtmlType"/>.
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; set; }

    /// <summary>
    /// Gets or sets the content value.
    /// </summary>
    [JsonPropertyName("value")]
    public required string Value { get; set; }
}
