using Arbiter.Communication.Twilio.Models;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Defines a client for sending SMS messages with the Twilio Programmable Messaging API.
/// </summary>
public interface ITwilioClient
{
    /// <summary>
    /// Sends the specified message using the Twilio create message API.
    /// </summary>
    /// <param name="request">The message to send.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to the <see cref="MessageCreateResponse"/> describing whether Twilio accepted the message.
    /// </returns>
    Task<MessageCreateResponse> SendMessage(MessageCreateRequest request, CancellationToken cancellationToken = default);
}
