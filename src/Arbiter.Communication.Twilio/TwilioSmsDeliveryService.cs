using System.Globalization;

using Arbiter.Communication.Sms;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Twilio.Clients;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

using TwilioHttpClient = Twilio.Http.HttpClient;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// Provides an implementation of <see cref="ISmsDeliveryService"/> that delivers SMS messages using Twilio.
/// </summary>
/// <remarks>
/// <para>
/// Each instance sends through its own <see cref="ITwilioRestClient"/>, the process wide <c>TwilioClient</c> is not used.
/// This allows multiple Twilio accounts in one application, see
/// <see cref="DependencyInjectionExtensions.AddKeyedTwilioSmsDeliver(Microsoft.Extensions.DependencyInjection.IServiceCollection, string, Action{SmsConfiguration}?)"/>.
/// </para>
/// <para>
/// The <see cref="SmsConfiguration.SenderNumber"/> is read from the options monitor on each send, so a configuration
/// reload applies to the next message. The credentials belong to the <see cref="ITwilioRestClient"/>, created once
/// for the instance; changing them requires a restart.
/// </para>
/// </remarks>
public partial class TwilioSmsDeliveryService : ISmsDeliveryService
{
    private readonly ILogger<TwilioSmsDeliveryService> _logger;
    private readonly IOptionsMonitor<SmsConfiguration> _options;
    private readonly string _optionsName;
    private readonly ITwilioRestClient _twilioClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwilioSmsDeliveryService"/> class.
    /// Creates a Twilio client for this instance with credentials from configuration.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="options">The monitor of the SMS configuration options, including Twilio credentials and sender number.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="SmsConfiguration"/> options to use, such as the key of keyed SMS services;
    /// <see langword="null"/> for the default options.
    /// </param>
    /// <exception cref="InvalidOperationException">Thrown if the Twilio credentials are not configured.</exception>
    public TwilioSmsDeliveryService(ILogger<TwilioSmsDeliveryService> logger, IOptionsMonitor<SmsConfiguration> options, string? optionsName = null)
        : this(logger, options, CreateClient(GetOptions(options, optionsName)), optionsName)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TwilioSmsDeliveryService"/> class using the specified Twilio client.
    /// </summary>
    /// <param name="logger">The logger used for diagnostic and error messages.</param>
    /// <param name="options">
    /// The monitor of the SMS configuration options. Only <see cref="SmsConfiguration.SenderNumber"/> is used, the
    /// credentials of <paramref name="twilioClient"/> are used to send messages.
    /// </param>
    /// <param name="twilioClient">The Twilio client used to send messages.</param>
    /// <param name="optionsName">
    /// The name of the <see cref="SmsConfiguration"/> options to use, such as the key of keyed SMS services;
    /// <see langword="null"/> for the default options.
    /// </param>
    public TwilioSmsDeliveryService(
        ILogger<TwilioSmsDeliveryService> logger,
        IOptionsMonitor<SmsConfiguration> options,
        ITwilioRestClient twilioClient,
        string? optionsName = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _twilioClient = twilioClient ?? throw new ArgumentNullException(nameof(twilioClient));
        _optionsName = optionsName ?? Options.DefaultName;
    }

    /// <summary>
    /// Gets the Twilio client used to send messages.
    /// </summary>
    internal ITwilioRestClient Client => _twilioClient;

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
            var messageResponse = await MessageResource
                .CreateAsync(
                    to: new PhoneNumber(message.Recipient),
                    from: new PhoneNumber(senderNumber),
                    body: message.Message,
                    client: _twilioClient
                )
                .ConfigureAwait(false);

            LogTwilioResponse(_logger, messageResponse.Status, messageResponse.Sid, messageResponse.To, messageResponse.ErrorMessage);

            if (messageResponse.ErrorCode.HasValue)
                return SmsResult.Fail($"SMS send failed with status {messageResponse.Status}");

            var segments = int.TryParse(messageResponse.NumSegments, CultureInfo.InvariantCulture, out var s) ? s : SmsSegment.Calculate(message.Message);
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
    internal static TwilioRestClient CreateClient(SmsConfiguration configuration, TwilioHttpClient? httpClient = null)
    {
        if (string.IsNullOrEmpty(configuration.UserName) || string.IsNullOrEmpty(configuration.Password))
            throw new InvalidOperationException("Twilio credentials are not configured. Set SmsConfiguration UserName and Password.");

        var accountSid = string.IsNullOrWhiteSpace(configuration.ServiceKey)
            ? null
            : configuration.ServiceKey;

        return new TwilioRestClient(
            username: configuration.UserName,
            password: configuration.Password,
            accountSid: accountSid,
            httpClient: httpClient);
    }

    private static SmsConfiguration GetOptions(IOptionsMonitor<SmsConfiguration> options, string? optionsName)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.Get(optionsName ?? Options.DefaultName);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending SMS to '{Recipient}' from '{Sender}' with message '{Message}' using Twilio")]
    private static partial void LogSendingSms(ILogger logger, string recipient, string sender, string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Twilio Message Response {Status}; Sid: {Sid}; Recipient: {Recipient}; Error: {ErrorMessage}")]
    private static partial void LogTwilioResponse(ILogger logger, object status, string sid, string recipient, string? errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error sending SMS to '{Recipient}': {ErrorMessage}")]
    private static partial void LogSendError(ILogger logger, Exception exception, string recipient, string errorMessage);
}
