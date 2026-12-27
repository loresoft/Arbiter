using MailKit;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MimeKit;

namespace Arbiter.Communication.Email;

/// <summary>
/// Provides an implementation of <see cref="IEmailDeliveryService"/> that delivers emails using SMTP via MailKit.
/// </summary>
/// <remarks>
/// <para>
/// This service composes and sends email messages using SMTP configuration options. It supports attachments, custom headers,
/// and logs protocol details for diagnostics. The service will attempt to authenticate if credentials are provided and will accept all SSL certificates.
/// </para>
/// <para>
/// The <see cref="EmailConfiguration"/> is read from the options monitor on each send, and each send opens its own
/// connection, so a configuration reload changes the server, credentials and recipient override of the next email.
/// </para>
/// </remarks>
public sealed partial class SmtpEmailDeliveryService : IEmailDeliveryService
{
    private readonly ILogger<SmtpEmailDeliveryService> _logger;
    private readonly IOptionsMonitor<EmailConfiguration> _options;
    private readonly string _optionsName;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmtpEmailDeliveryService"/> class.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="emailOptions">The monitor of the email configuration options.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="EmailConfiguration"/> options to use, such as the key of keyed email services;
    /// <see langword="null"/> for the default options.
    /// </param>
    public SmtpEmailDeliveryService(
        ILogger<SmtpEmailDeliveryService> logger,
        IOptionsMonitor<EmailConfiguration> emailOptions,
        string? optionsName = null)
    {
        _logger = logger;
        _options = emailOptions;
        _optionsName = optionsName ?? Options.DefaultName;
    }

    /// <summary>
    /// Sends the specified <see cref="EmailMessage"/> asynchronously using SMTP.
    /// </summary>
    /// <param name="emailMessage">The email message to send, including sender, recipients, content, headers, and attachments.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to an <see cref="EmailResult"/> indicating whether the email was sent successfully,
    /// including any error message or exception if the operation failed.
    /// </returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "MA0004:Use Task.ConfigureAwait", Justification = "<Pending>")]
    public async Task<EmailResult> Send(EmailMessage emailMessage, CancellationToken cancellationToken = default)
    {
        // read once, a configuration reload must not mix values within one email
        var emailServer = _options.Get(_optionsName);

        var host = emailServer.Server ?? "localhost";
        var port = emailServer.Port;
        var useSsl = emailServer.UseSSL;

        var userName = emailServer.UserName;
        var password = emailServer.Password;

        var recipients = emailMessage.Recipients.ToString();

        var truncatedSubject = emailMessage.Content.Subject;
        if (truncatedSubject.Length > 100)
            truncatedSubject = truncatedSubject[..100];

        LogSendingEmail(_logger, recipients, truncatedSubject, host);

        await using var logStream = new MemoryStream();

        try
        {
            emailMessage = OverrideRecipient(emailMessage, emailServer.RecipientOverride);
            var mimeMessage = ConvertMessage(emailMessage);


            // make sure there is a from address
            if (mimeMessage.From.Count == 0)
                mimeMessage.From.Add(CreateAddress(emailServer.FromAddress, emailServer.FromName));

            using var logger = new ProtocolLogger(logStream, leaveOpen: true);
            using var client = new MailKit.Net.Smtp.SmtpClient(logger);

            // accept all SSL certificates
            client.ServerCertificateValidationCallback = (_, __, ___, ____) => true;

            await client.ConnectAsync(host, port, useSsl, cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(userName) && !string.IsNullOrEmpty(password))
                await client.AuthenticateAsync(userName, password, cancellationToken).ConfigureAwait(false);

            await client.SendAsync(mimeMessage, cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);

            LogEmailSent(_logger, recipients, truncatedSubject, host);
            return EmailResult.Success("Email sent successfully");
        }
        catch (Exception ex)
        {
            LogEmailSendError(_logger, recipients, truncatedSubject, host, ex);
            return EmailResult.Fail("An error occurred while sending the email", ex);
        }
        finally
        {
            await WriteLogStream(logStream, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes the SMTP protocol log to the logger if trace logging is enabled.
    /// </summary>
    /// <param name="logStream">The memory stream containing the protocol log.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    private async Task WriteLogStream(MemoryStream logStream, CancellationToken cancellationToken)
    {
        if (logStream.Length == 0 || !_logger.IsEnabled(LogLevel.Trace))
            return;

        logStream.Seek(0, SeekOrigin.Begin);

        using var reader = new StreamReader(logStream);
        var logContent = await reader
            .ReadToEndAsync(cancellationToken)
            .ConfigureAwait(false);

        LogSmtpProtocol(_logger, logContent);
    }

    /// <summary>
    /// Converts an <see cref="EmailMessage"/> to a <see cref="MimeMessage"/> for SMTP delivery.
    /// </summary>
    /// <param name="emailMessage">The email message to convert.</param>
    /// <returns>A <see cref="MimeMessage"/> representing the email message.</returns>
    private static MimeMessage ConvertMessage(EmailMessage emailMessage)
    {
        var message = new MimeMessage();
        message.Subject = emailMessage.Content.Subject;
        message.From.Add(CreateAddress(emailMessage.Senders.From));

        if (emailMessage.Senders.ReplyTo?.Count > 0)
        {
            foreach (var replyTo in emailMessage.Senders.ReplyTo)
                message.ReplyTo.Add(CreateAddress(replyTo));
        }

        foreach (var to in emailMessage.Recipients.To)
        {
            message.To.Add(CreateAddress(to));
        }

        if (emailMessage.Recipients.Cc?.Count > 0)
        {
            foreach (var cc in emailMessage.Recipients.Cc)
                message.Cc.Add(CreateAddress(cc));
        }

        if (emailMessage.Recipients.Bcc?.Count > 0)
        {
            foreach (var bcc in emailMessage.Recipients.Bcc)
                message.Bcc.Add(CreateAddress(bcc));
        }

        if (emailMessage.Headers?.Count > 0)
        {
            foreach (var header in emailMessage.Headers)
                message.Headers.Add(header.Key, header.Value);
        }

        var builder = new BodyBuilder();
        builder.TextBody = emailMessage.Content.TextBody;
        builder.HtmlBody = emailMessage.Content.HtmlBody;

        if (emailMessage.Attachments != null)
        {
            foreach (var attachment in emailMessage.Attachments)
            {
                var contentBytes = attachment.Content.ToArray();

                _ = ContentType.TryParse(attachment.ContentType, out var contentType);
                if (contentType == null)
                {
                    var mimeType = MimeTypes.GetMimeType(attachment.Name);
                    _ = ContentType.TryParse(mimeType, out contentType);
                }

                contentType ??= new ContentType("application", "octet-stream");
                builder.Attachments.Add(attachment.Name, contentBytes, contentType);
            }
        }

        message.Body = builder.ToMessageBody();

        return message;
    }

    /// <summary>
    /// Creates a <see cref="MailboxAddress"/> from an <see cref="EmailAddress"/>.
    /// </summary>
    /// <param name="sender">The email address and optional display name.</param>
    /// <returns>A <see cref="MailboxAddress"/> instance.</returns>
    private static MailboxAddress CreateAddress(EmailAddress sender)
        => new(sender.DisplayName ?? sender.Address, sender.Address);

    /// <summary>
    /// Creates a <see cref="MailboxAddress"/> from an address and optional display name.
    /// </summary>
    /// <param name="address">The email address.</param>
    /// <param name="name">The optional display name.</param>
    /// <returns>A <see cref="MailboxAddress"/> instance.</returns>
    private static MailboxAddress CreateAddress(string address, string? name = null)
        => new(name ?? address, address);

    /// <summary>
    /// Overrides the recipient of the email message if a recipient override is configured.
    /// </summary>
    /// <param name="emailMessage">The email message to modify.</param>
    /// <param name="recipientOverride">The configured recipient override, or <see langword="null"/> when not set.</param>
    /// <returns>The modified email message with the overridden recipient.</returns>
    private EmailMessage OverrideRecipient(EmailMessage emailMessage, string? recipientOverride)
    {
        if (string.IsNullOrWhiteSpace(recipientOverride))
            return emailMessage;

        var originalRecipients = emailMessage.Recipients.ToString();
        var overrideAddress = new EmailAddress(recipientOverride);
        var htmlMessage = $"{emailMessage.Content.HtmlBody}<p>Original Recipients: {originalRecipients}</p>";

        LogRecipientOverride(_logger, recipientOverride, originalRecipients);

        return emailMessage with
        {
            Recipients = new EmailRecipients { To = [overrideAddress] },
            Content = emailMessage.Content with { HtmlBody = htmlMessage },
        };
    }


    [LoggerMessage(1, LogLevel.Debug, "Sending email to '{Recipients}' with subject '{Subject}' using Host '{SmtpHost}'")]
    static partial void LogSendingEmail(ILogger logger, string recipients, string subject, string? smtpHost);

    [LoggerMessage(2, LogLevel.Information, "Sent email to '{Recipients}' with subject '{Subject}' using Host '{SmtpHost}'")]
    static partial void LogEmailSent(ILogger logger, string recipients, string subject, string? smtpHost);

    [LoggerMessage(3, LogLevel.Error, "Error sending email to '{Recipients}' with subject '{Subject}' using Host '{SmtpHost}'")]
    static partial void LogEmailSendError(ILogger logger, string recipients, string subject, string? smtpHost, Exception exception);

    [LoggerMessage(4, LogLevel.Trace, "SMTP Protocol Log:\n{LogContent}")]
    static partial void LogSmtpProtocol(ILogger logger, string logContent);

    [LoggerMessage(5, LogLevel.Information, "Overriding email recipient to '{RecipientOverride}'; Original Recipients: {OriginalRecipients}")]
    static partial void LogRecipientOverride(ILogger logger, string recipientOverride, string originalRecipients);
}
