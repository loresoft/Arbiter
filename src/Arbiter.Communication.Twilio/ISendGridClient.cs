using Arbiter.Communication.Twilio.Models;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Defines a client for sending emails with the SendGrid v3 mail send API.
/// </summary>
public interface ISendGridClient
{
    /// <summary>
    /// Sends the specified email request using the SendGrid v3 mail send API.
    /// </summary>
    /// <param name="request">The email to send.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to the <see cref="MailSendResponse"/> describing whether SendGrid accepted the email.
    /// </returns>
    Task<MailSendResponse> SendEmail(MailSendRequest request, CancellationToken cancellationToken = default);
}
