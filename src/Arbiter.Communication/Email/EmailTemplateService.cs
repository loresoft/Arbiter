using Arbiter.Communication.Template;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Email;

/// <summary>
/// Provides functionality for sending template emails by applying models to templates and delivering the result to recipients.
/// </summary>
/// <remarks>
/// <para>
/// This service supports loading templates from embedded resources, applying model data, and sending emails using the configured delivery service.
/// </para>
/// <para>
/// The <see cref="EmailConfiguration"/> is read from the options monitor on each send, so a configuration reload
/// changes the sender and subject prefix of the next email.
/// </para>
/// </remarks>
public partial class EmailTemplateService : IEmailTemplateService
{
    private readonly IOptionsMonitor<EmailConfiguration> _options;
    private readonly string _optionsName;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailTemplateService"/> class.
    /// </summary>
    /// <param name="logger">The logger for diagnostic and error messages.</param>
    /// <param name="options">The monitor of the email options containing sender and template configuration.</param>
    /// <param name="templateService">The template service for applying models to templates.</param>
    /// <param name="deliveryService">The service responsible for delivering emails.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="EmailConfiguration"/> options to use, such as the key of keyed email services;
    /// <see langword="null"/> for the default options.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="logger"/>, <paramref name="options"/>, <paramref name="templateService"/>, or <paramref name="deliveryService"/> is <see langword="null"/>.
    /// </exception>
    public EmailTemplateService(
        ILogger<EmailTemplateService> logger,
        IOptionsMonitor<EmailConfiguration> options,
        ITemplateService templateService,
        IEmailDeliveryService deliveryService,
        string? optionsName = null)
    {
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        TemplateService = templateService ?? throw new ArgumentNullException(nameof(templateService));
        DeliveryService = deliveryService ?? throw new ArgumentNullException(nameof(deliveryService));
        _optionsName = optionsName ?? Microsoft.Extensions.Options.Options.DefaultName;
    }

    /// <summary>
    /// Gets the logger used for diagnostic and error messages.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Gets the current email configuration options.
    /// </summary>
    /// <value>
    /// The named <see cref="EmailConfiguration"/>, read from the options monitor on each access so a configuration
    /// reload is applied. Read it once per operation to use consistent values.
    /// </value>
    protected EmailConfiguration Options => _options.Get(_optionsName);

    /// <summary>
    /// Gets the template service for applying models to templates.
    /// </summary>
    protected ITemplateService TemplateService { get; }

    /// <summary>
    /// Gets the service responsible for delivering emails.
    /// </summary>
    protected IEmailDeliveryService DeliveryService { get; }

    /// <summary>
    /// Sends an email using a named template, binding the specified model to the template and delivering it to the given recipients.
    /// </summary>
    /// <typeparam name="TModel">The type of the model used for template binding.</typeparam>
    /// <param name="templateName">The name of the template to use for the email.</param>
    /// <param name="emailModel">The model containing data to bind to the template.</param>
    /// <param name="recipients">The recipients of the email, including To, Cc, and Bcc addresses.</param>
    /// <param name="senders">The sender and optional reply-to addresses for the email. If <see langword="null"/>, default senders from configuration are used.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to an <see cref="EmailResult"/> indicating the outcome of the send operation,
    /// including success status, message, and any exception details.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown if <paramref name="templateName"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="emailModel"/> is <see langword="null"/>.</exception>
    /// <exception cref="Exception">Thrown if an error occurs during template loading or email sending.</exception>
    public async Task<EmailResult> Send<TModel>(
        string templateName,
        TModel emailModel,
        EmailRecipients recipients,
        EmailSenders? senders = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(templateName);
        ArgumentNullException.ThrowIfNull(emailModel);

        try
        {
            if (!TemplateService.TryGetTemplate<EmailTemplate>(templateName, out var emailTemplate))
            {
                LogTemplateNotFound(Logger, templateName);
                return EmailResult.Fail($"Could not find template '{templateName}'");
            }

            return await SendTemplate(templateName, emailTemplate, emailModel, recipients, senders, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogError(Logger, ex, nameof(Send), ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Sends an email using the provided <see cref="EmailTemplate"/>, binding the specified model and delivering it to the given recipients.
    /// </summary>
    /// <typeparam name="TModel">The type of the model used for template binding.</typeparam>
    /// <param name="emailTemplate">The email template to use for the message.</param>
    /// <param name="emailModel">The model containing data to bind to the template.</param>
    /// <param name="recipients">The recipients of the email, including To, Cc, and Bcc addresses.</param>
    /// <param name="senders">The sender and optional reply-to addresses for the email. If <see langword="null"/>, default senders from configuration are used.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to an <see cref="EmailResult"/> indicating the outcome of the send operation,
    /// including success status, message, and any exception details.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="emailModel"/> is <see langword="null"/>.</exception>
    /// <exception cref="Exception">Thrown if an error occurs during template application or email sending.</exception>
    public Task<EmailResult> Send<TModel>(
        EmailTemplate emailTemplate,
        TModel emailModel,
        EmailRecipients recipients,
        EmailSenders? senders = null,
        CancellationToken cancellationToken = default)
    {
        return SendTemplate(null, emailTemplate, emailModel, recipients, senders, cancellationToken);
    }

    private async Task<EmailResult> SendTemplate<TModel>(
        string? templateName,
        EmailTemplate emailTemplate,
        TModel emailModel,
        EmailRecipients recipients,
        EmailSenders? senders,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(emailModel);

        try
        {
            var subjectName = GetCacheName(templateName, nameof(EmailTemplate.Subject));
            var htmlBodyName = GetCacheName(templateName, nameof(EmailTemplate.HtmlBody));
            var textBodyName = GetCacheName(templateName, nameof(EmailTemplate.TextBody));

            var subject = TemplateService.ApplyTemplate(subjectName, emailTemplate.Subject, emailModel);
            var htmlBody = TemplateService.ApplyTemplate(htmlBodyName, emailTemplate.HtmlBody, emailModel);
            var textBody = TemplateService.ApplyTemplate(textBodyName, emailTemplate.TextBody, emailModel);

            // read once, a configuration reload must not mix values within one email
            var options = Options;

            var localSenders = senders ?? new EmailSenders(new EmailAddress(options.FromAddress, options.FromName));

            if (string.IsNullOrWhiteSpace(localSenders.From.Address))
            {
                LogFromAddressNotConfigured(Logger);
                return EmailResult.Fail("From address is not configured.");
            }

            if (!string.IsNullOrEmpty(options.SubjectPrefix))
                subject = $"{options.SubjectPrefix} {subject}";

            var content = new EmailContent(subject, htmlBody, textBody);
            var message = new EmailMessage(localSenders, recipients, content);

            return await DeliveryService.Send(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogError(Logger, ex, nameof(Send), ex.Message);
            throw;
        }
    }

    private static string? GetCacheName(string? templateName, string part)
        => string.IsNullOrEmpty(templateName) ? null : $"{templateName}:{part}";

    [LoggerMessage(LogLevel.Error, "Could not find email template: {templateName}")]
    private static partial void LogTemplateNotFound(ILogger logger, string templateName);

    [LoggerMessage(LogLevel.Error, "From address is not configured in EmailOptions.")]
    private static partial void LogFromAddressNotConfigured(ILogger logger);

    [LoggerMessage(LogLevel.Error, "Error {methodName}: {errorMessage}")]
    private static partial void LogError(ILogger logger, Exception exception, string methodName, string errorMessage);
}
