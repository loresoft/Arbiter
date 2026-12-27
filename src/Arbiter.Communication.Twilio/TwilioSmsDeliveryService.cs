using System.Globalization;
using System.Net;

using Arbiter.Communication.Sms;
using Arbiter.Communication.Twilio.Models;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Provides an implementation of <see cref="ISmsDeliveryService"/> that delivers SMS messages using Twilio.
/// </summary>
/// <remarks>
/// <para>
/// Each instance sends through its own <see cref="ITwilioClient"/>, which allows multiple Twilio accounts in one application, see
/// <see cref="DependencyInjectionExtensions.AddKeyedTwilioSmsDeliver(Microsoft.Extensions.DependencyInjection.IServiceCollection, string, Action{SmsConfiguration}?)"/>.
/// </para>
/// <para>
/// The <see cref="SmsConfiguration.SenderNumber"/> is read from the options monitor on each send, so a configuration
/// reload applies to the next message. The credentials belong to the <see cref="ITwilioClient"/>, which this
/// singleton keeps for the application's lifetime; changing them requires a restart.
/// </para>
/// </remarks>
public partial class TwilioSmsDeliveryService : ISmsDeliveryService
{
    private readonly ILogger<TwilioSmsDeliveryService> _logger;
    private readonly ITwilioClient _twilioClient;
    private readonly IOptionsMonitor<SmsConfiguration> _options;
    private readonly string _optionsName;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwilioSmsDeliveryService"/> class.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="twilioClient">The Twilio client used to send messages.</param>
    /// <param name="options">
    /// The monitor of the SMS configuration options. Only <see cref="SmsConfiguration.SenderNumber"/> is used, the
    /// credentials of <paramref name="twilioClient"/> are used to send messages.
    /// </param>
    /// <param name="optionsName">
    /// The name of the <see cref="SmsConfiguration"/> options to use, such as the key of keyed SMS services;
    /// <see langword="null"/> for the default options.
    /// </param>
    public TwilioSmsDeliveryService(
        ILogger<TwilioSmsDeliveryService> logger,
        ITwilioClient twilioClient,
        IOptionsMonitor<SmsConfiguration> options,
        string? optionsName = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _twilioClient = twilioClient ?? throw new ArgumentNullException(nameof(twilioClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _optionsName = optionsName ?? Options.DefaultName;
    }

    /// <summary>
    /// Gets the Twilio client used to send messages.
    /// </summary>
    internal ITwilioClient Client => _twilioClient;

    /// <summary>
    /// Sends the specified <see cref="SmsMessage"/> asynchronously using Twilio.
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
            var request = new MessageCreateRequest
            {
                To = message.Recipient,
                From = senderNumber,
                Body = message.Message,
            };

            var response = await _twilioClient
                .SendMessage(request, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                LogSendFailed(_logger, message.Recipient, response.StatusCode, response.Error?.Code, response.Error?.Message ?? response.Body);

                var errorMessage = string.IsNullOrEmpty(response.Error?.Message)
                    ? $"SMS send failed with status {response.StatusCode}"
                    : $"SMS send failed with status {response.StatusCode}: {response.Error.Message}";

                return SmsResult.Fail(errorMessage);
            }

            var resource = response.Message;

            LogTwilioResponse(_logger, resource?.Status, resource?.Sid, resource?.To ?? message.Recipient, resource?.ErrorMessage);

            if (resource?.ErrorCode is not null)
                return SmsResult.Fail($"SMS send failed with status {resource.Status}");

            var segments = int.TryParse(resource?.NumSegments, CultureInfo.InvariantCulture, out var s) ? s : SmsSegment.Calculate(message.Message);
            return SmsResult.Success("SMS sent successfully.", segments);
        }
        catch (Exception ex)
        {
            LogSendError(_logger, ex, message.Recipient, ex.Message);
            return SmsResult.Fail("An error occurred while sending the SMS", ex);
        }
    }

    /// <summary>
    /// Creates a Twilio client with the credentials from the specified configuration.
    /// </summary>
    /// <remarks>
    /// Auth Token: <see cref="SmsConfiguration.UserName"/> = Account SID, <see cref="SmsConfiguration.Password"/> = Auth Token.
    /// API Key: <see cref="SmsConfiguration.UserName"/> = API Key SID, <see cref="SmsConfiguration.Password"/> = API Key Secret,
    /// <see cref="SmsConfiguration.ServiceKey"/> = Account SID.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown if the Twilio credentials are not configured.</exception>
    internal static TwilioClient CreateClient(HttpClient httpClient, SmsConfiguration configuration, string? optionsName = null)
    {
        if (string.IsNullOrWhiteSpace(configuration.UserName) || string.IsNullOrWhiteSpace(configuration.Password))
        {
            var name = string.IsNullOrEmpty(optionsName) ? "default" : $"'{optionsName}'";
            throw new InvalidOperationException($"Twilio credentials are not configured for {name} SMS services. Set SmsConfiguration UserName and Password.");
        }

        return new TwilioClient(
            httpClient: httpClient,
            username: configuration.UserName,
            password: configuration.Password,
            accountSid: configuration.ServiceKey);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending SMS to '{Recipient}' from '{Sender}' with message '{Message}' using Twilio")]
    private static partial void LogSendingSms(ILogger logger, string recipient, string sender, string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Twilio Message Response {Status}; Sid: {Sid}; Recipient: {Recipient}; Error: {ErrorMessage}")]
    private static partial void LogTwilioResponse(ILogger logger, string? status, string? sid, string recipient, string? errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error sending SMS to '{Recipient}', Twilio responded with status {StatusCode}; Code: {ErrorCode}; Error: {ErrorMessage}")]
    private static partial void LogSendFailed(ILogger logger, string recipient, HttpStatusCode statusCode, int? errorCode, string? errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error sending SMS to '{Recipient}': {ErrorMessage}")]
    private static partial void LogSendError(ILogger logger, Exception exception, string recipient, string errorMessage);
}
