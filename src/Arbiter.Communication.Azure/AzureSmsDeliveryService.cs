using Arbiter.Communication.Sms;

using Azure.Communication.Sms;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Azure;

/// <summary>
/// Provides an implementation of <see cref="ISmsDeliveryService"/> that delivers SMS messages using Azure Communication Services.
/// </summary>
/// <remarks>
/// The <see cref="SmsConfiguration.SenderNumber"/> is read from the options monitor on each send, so a configuration
/// reload applies to the next message. The connection string belongs to the singleton <see cref="SmsClient"/>;
/// changing it requires a restart.
/// </remarks>
public partial class AzureSmsDeliveryService : ISmsDeliveryService
{
    private readonly ILogger<AzureSmsDeliveryService> _logger;
    private readonly SmsClient _smsClient;
    private readonly IOptionsMonitor<SmsConfiguration> _options;
    private readonly string _optionsName;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureSmsDeliveryService"/> class.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="smsClient">The Azure Communication Services SMS client.</param>
    /// <param name="options">The monitor of the SMS configuration options.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="SmsConfiguration"/> options to use; <see langword="null"/> for the default options.
    /// </param>
    public AzureSmsDeliveryService(
        ILogger<AzureSmsDeliveryService> logger,
        SmsClient smsClient,
        IOptionsMonitor<SmsConfiguration> options,
        string? optionsName = null)
    {
        _logger = logger;
        _smsClient = smsClient;
        _options = options;
        _optionsName = optionsName ?? Options.DefaultName;
    }

    /// <summary>
    /// Sends the specified <see cref="SmsMessage"/> asynchronously using Azure Communication Services.
    /// </summary>
    /// <param name="message">The SMS message to send, including sender, recipient, and message content.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> that resolves to an <see cref="SmsResult"/> indicating whether the SMS was sent successfully,
    /// including any error message or exception if the operation failed.
    /// </returns>
    public async Task<SmsResult> Send(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var truncatedMessage = message.Message;
        if (truncatedMessage.Length > 50)
            truncatedMessage = truncatedMessage[..50];

        var senderNumber = !string.IsNullOrEmpty(message.Sender)
            ? message.Sender
            : _options.Get(_optionsName).SenderNumber;

        LogSendingSms(_logger, message.Recipient, senderNumber, truncatedMessage);

        try
        {
            var results = await _smsClient
                .SendAsync(
                    from: senderNumber,
                    to: message.Recipient,
                    message: message.Message,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);

            if (results.Value.Successful)
            {
                var segments = SmsSegment.Calculate(message.Message);
                LogSmsSent(_logger, message.Recipient, truncatedMessage, segments);
                return SmsResult.Success("SMS sent successfully.", segments);
            }

            LogSmsSendError(_logger, message.Recipient, truncatedMessage);
            return SmsResult.Fail($"Error sending SMS: {results.Value.ErrorMessage}");
        }
        catch (Exception ex)
        {
            LogSmsSendException(_logger, message.Recipient, truncatedMessage, ex.Message, ex);
            return SmsResult.Fail("An error occurred while sending the SMS", ex);
        }
    }


    [LoggerMessage(1, LogLevel.Debug, "Sending SMS to '{Recipient}' from '{Sender} with message '{Message}' using Azure Communication")]
    static partial void LogSendingSms(ILogger logger, string recipient, string? sender, string message);

    [LoggerMessage(2, LogLevel.Information, "Sent SMS to '{Recipient}' with message '{Message}' using segments {Segments}")]
    static partial void LogSmsSent(ILogger logger, string recipient, string message, int? segments);

    [LoggerMessage(3, LogLevel.Error, "Error sending SMS to '{Recipient}' with message '{Message}'")]
    static partial void LogSmsSendError(ILogger logger, string recipient, string message);

    [LoggerMessage(4, LogLevel.Error, "Error sending SMS to '{Recipient}' with message '{Message}': {ErrorMessage}")]
    static partial void LogSmsSendException(ILogger logger, string recipient, string message, string errorMessage, Exception exception);
}
