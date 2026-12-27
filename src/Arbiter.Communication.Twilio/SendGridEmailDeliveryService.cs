using Arbiter.Communication.Email;
using Arbiter.Communication.Twilio.Models;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Provides an implementation of <see cref="IEmailDeliveryService"/> that delivers emails using SendGrid.
/// </summary>
/// <remarks>
/// The <see cref="EmailConfiguration.RecipientOverride"/> is read from the options monitor on each send, so a
/// configuration reload applies to the next email. The API key belongs to <see cref="ISendGridClient"/>, which this
/// singleton keeps for the application's lifetime; changing it requires a restart.
/// </remarks>
public partial class SendGridEmailDeliveryService : IEmailDeliveryService
{
    private readonly ILogger<SendGridEmailDeliveryService> _logger;
    private readonly ISendGridClient _sendGridClient;
    private readonly IOptionsMonitor<EmailConfiguration> _options;
    private readonly string _optionsName;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendGridEmailDeliveryService"/> class.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="sendGridClient">The SendGrid client used to send emails.</param>
    /// <param name="options">The monitor of the email configuration options.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="EmailConfiguration"/> options to use, such as the key of keyed email services;
    /// <see langword="null"/> for the default options.
    /// </param>
    public SendGridEmailDeliveryService(
        ILogger<SendGridEmailDeliveryService> logger,
        ISendGridClient sendGridClient,
        IOptionsMonitor<EmailConfiguration> options,
        string? optionsName = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _sendGridClient = sendGridClient ?? throw new ArgumentNullException(nameof(sendGridClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _optionsName = optionsName ?? Options.DefaultName;
    }

    /// <summary>
    /// Sends the specified <see cref="EmailMessage"/> asynchronously using SendGrid.
    /// </summary>
    /// <param name="emailMessage">The email message to send, including sender, recipients, content, headers, and attachments.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to an <see cref="EmailResult"/> indicating whether the email was sent successfully,
    /// including any error message or exception if the operation failed.
    /// </returns>
    public async Task<EmailResult> Send(
        EmailMessage emailMessage,
        CancellationToken cancellationToken = default)
    {
        var recipients = emailMessage.Recipients.ToString();

        var truncatedSubject = emailMessage.Content.Subject;
        if (truncatedSubject.Length > 100)
            truncatedSubject = truncatedSubject[..100];

        LogSendingEmailSendGrid(_logger, recipients, truncatedSubject);

        try
        {
            emailMessage = OverrideRecipient(emailMessage);
            var message = ConvertMessage(emailMessage);

            var response = await _sendGridClient
                .SendEmail(message, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                LogEmailSentSendGrid(_logger, recipients, truncatedSubject);
                return EmailResult.Success("Email sent successfully.");
            }

            LogEmailSendErrorSendGrid(_logger, recipients, truncatedSubject, response.StatusCode, response.Body);
            return EmailResult.Fail($"Email send failed with status {response.StatusCode}");
        }
        catch (Exception ex)
        {
            LogEmailSendExceptionSendGrid(_logger, recipients, truncatedSubject, ex.Message, ex);
            return EmailResult.Fail("An error occurred while sending the email", ex);
        }
    }

    private static MailSendRequest ConvertMessage(EmailMessage emailMessage)
    {
        // recipients are handled via personalizations
        var personalization = CreatePersonalization(emailMessage);

        var message = new MailSendRequest
        {
            From = ConvertEmail(emailMessage.Senders.From),
            Subject = emailMessage.Content.Subject,
            Personalizations = [personalization],
            Content = CreateContent(emailMessage.Content),
        };

        // reply_to and reply_to_list cannot be combined
        var replyTo = emailMessage.Senders.ReplyTo;
        if (replyTo?.Count == 1)
            message.ReplyTo = ConvertEmail(replyTo[0]);
        else if (replyTo?.Count > 1)
            message.ReplyToList = [.. replyTo.Select(ConvertEmail)];

        if (emailMessage.Attachments?.Count > 0)
            message.Attachments = [.. emailMessage.Attachments.Select(ConvertAttachment)];

        return message;
    }

    private static List<Content> CreateContent(EmailContent emailContent)
    {
        var contents = new List<Content>();

        // SendGrid requires text/plain before text/html
        if (!string.IsNullOrEmpty(emailContent.TextBody))
            contents.Add(new Content(Content.PlainTextType, emailContent.TextBody));

        if (!string.IsNullOrEmpty(emailContent.HtmlBody))
            contents.Add(new Content(Content.HtmlType, emailContent.HtmlBody));

        return contents;
    }

    private static Personalization CreatePersonalization(EmailMessage emailMessage)
    {
        var personalization = new Personalization();

        foreach (var recipient in emailMessage.Recipients.To)
            personalization.To.Add(ConvertEmail(recipient));

        if (emailMessage.Recipients.Cc?.Count > 0)
        {
            foreach (var cc in emailMessage.Recipients.Cc)
            {
                var emailAddress = ConvertEmail(cc);

                // SendGrid requires at least one "To" recipient
                if (personalization.To.Count == 0)
                {
                    personalization.To.Add(emailAddress);
                }
                else
                {
                    personalization.Cc ??= [];
                    personalization.Cc.Add(emailAddress);
                }
            }
        }

        if (emailMessage.Recipients.Bcc?.Count > 0)
        {
            foreach (var bcc in emailMessage.Recipients.Bcc)
            {
                var emailAddress = ConvertEmail(bcc);

                // SendGrid requires at least one "To" recipient
                if (personalization.To.Count == 0)
                {
                    personalization.To.Add(emailAddress);
                }
                else
                {
                    personalization.Bcc ??= [];
                    personalization.Bcc.Add(emailAddress);
                }
            }
        }

        if (emailMessage.Headers?.Count > 0)
        {
            personalization.Headers ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in emailMessage.Headers)
                personalization.Headers[header.Key] = header.Value;
        }

        return personalization;
    }

    private static Attachment ConvertAttachment(EmailAttachment attachment)
    {
        var isInline = !string.IsNullOrEmpty(attachment.ContentId);

        return new Attachment
        {
            Content = Convert.ToBase64String(attachment.Content),
            Filename = attachment.Name,
            Type = attachment.ContentType,
            Disposition = isInline ? Attachment.InlineDisposition : Attachment.AttachmentDisposition,
            ContentId = isInline ? attachment.ContentId : null,
        };
    }

    private static Models.EmailAddress ConvertEmail(Email.EmailAddress emailAddress)
        => new(emailAddress.Address, emailAddress.DisplayName);

    /// <summary>
    /// Overrides the recipient of the email message if a recipient override is configured.
    /// </summary>
    /// <param name="emailMessage">The email message to modify.</param>
    /// <returns>The modified email message with the overridden recipient.</returns>
    private EmailMessage OverrideRecipient(EmailMessage emailMessage)
    {
        var recipientOverride = _options.Get(_optionsName).RecipientOverride;
        if (string.IsNullOrWhiteSpace(recipientOverride))
            return emailMessage;

        var originalRecipients = emailMessage.Recipients.ToString();
        var overrideAddress = new Email.EmailAddress(recipientOverride);

        var htmlMessage = !string.IsNullOrEmpty(emailMessage.Content.HtmlBody)
            ? $"{emailMessage.Content.HtmlBody}<p>Original Recipients: {originalRecipients}</p>"
            : emailMessage.Content.HtmlBody;

        var textMessage = !string.IsNullOrEmpty(emailMessage.Content.TextBody)
            ? $"{emailMessage.Content.TextBody}\n\nOriginal Recipients: {originalRecipients}"
            : emailMessage.Content.TextBody;

        LogRecipientOverride(_logger, recipientOverride, originalRecipients);

        return emailMessage with
        {
            Recipients = new EmailRecipients { To = [overrideAddress] },
            Content = emailMessage.Content with { HtmlBody = htmlMessage, TextBody = textMessage },
        };
    }


    [LoggerMessage(1, LogLevel.Debug, "Sending email to '{Recipients}' with subject '{Subject}' using SendGrid")]
    static partial void LogSendingEmailSendGrid(ILogger logger, string recipients, string subject);

    [LoggerMessage(2, LogLevel.Information, "Sent email to '{Recipients}' with subject '{Subject}'")]
    static partial void LogEmailSentSendGrid(ILogger logger, string recipients, string subject);

    [LoggerMessage(3, LogLevel.Error, "Error sending email to '{Recipients}' with subject '{Subject}'; Status: {Status};\n{Body}")]
    static partial void LogEmailSendErrorSendGrid(ILogger logger, string recipients, string subject, System.Net.HttpStatusCode status, string? body);

    [LoggerMessage(4, LogLevel.Error, "Error sending email to '{Recipients}' with subject '{Subject}': {ErrorMessage}")]
    static partial void LogEmailSendExceptionSendGrid(ILogger logger, string recipients, string subject, string errorMessage, Exception exception);

    [LoggerMessage(5, LogLevel.Information, "Overriding email recipient to '{RecipientOverride}'; Original Recipients: {OriginalRecipients}")]
    static partial void LogRecipientOverride(ILogger logger, string recipientOverride, string originalRecipients);
}
