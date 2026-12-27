using System.Net;

namespace Arbiter.Communication.Twilio.Models;

/// <summary>
/// Represents the result of a Twilio create message request.
/// </summary>
/// <remarks>
/// Twilio returns <see cref="HttpStatusCode.Created"/> with the <see cref="MessageResource"/> when the message is queued for delivery.
/// </remarks>
public class MessageCreateResponse
{
    /// <summary>
    /// Gets the HTTP status code of the response.
    /// </summary>
    public required HttpStatusCode StatusCode { get; init; }

    /// <summary>
    /// Gets a value indicating whether the message was accepted for delivery.
    /// </summary>
    public bool IsSuccessStatusCode => (int)StatusCode is >= 200 and <= 299;

    /// <summary>
    /// Gets the message resource parsed from the response body of a successful request.
    /// </summary>
    public MessageResource? Message { get; init; }

    /// <summary>
    /// Gets the raw response body, when the response has a body.
    /// </summary>
    public string? Body { get; init; }

    /// <summary>
    /// Gets the error parsed from the response body of a failed request.
    /// </summary>
    public TwilioErrorResponse? Error { get; init; }
}
