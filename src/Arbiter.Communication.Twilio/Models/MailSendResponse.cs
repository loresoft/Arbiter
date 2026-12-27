using System.Net;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the result of a SendGrid v3 mail send request.
/// </summary>
/// <remarks>
/// SendGrid returns <see cref="HttpStatusCode.Accepted"/> with no body when the email is queued for delivery.
/// </remarks>
public class MailSendResponse
{
    /// <summary>
    /// Gets the HTTP status code of the response.
    /// </summary>
    public required HttpStatusCode StatusCode { get; init; }

    /// <summary>
    /// Gets a value indicating whether the email was accepted for delivery.
    /// </summary>
    public bool IsSuccessStatusCode => (int)StatusCode is >= 200 and <= 299;

    /// <summary>
    /// Gets the ID of the accepted message from the <c>X-Message-Id</c> response header.
    /// </summary>
    public string? MessageId { get; init; }

    /// <summary>
    /// Gets the raw response body, when the response has a body.
    /// </summary>
    public string? Body { get; init; }

    /// <summary>
    /// Gets the errors parsed from the response body of a failed request.
    /// </summary>
    public ErrorResponse? Error { get; init; }
}
