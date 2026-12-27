using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Arbiter.Communication.Twilio.Models;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// A client for sending emails with the SendGrid v3 mail send API.
/// </summary>
/// <remarks>
/// Requests are sent to the <see cref="HttpClient.BaseAddress"/> of the <see cref="HttpClient"/>, or
/// <see cref="DefaultBaseAddress"/> when not set. Set the base address to <c>https://api.eu.sendgrid.com/</c>
/// to use the SendGrid EU data residency region. The API key is sent per request, so the <see cref="HttpClient"/> can be shared.
/// </remarks>
public class SendGridClient : ISendGridClient
{
    /// <summary>
    /// The name of the <see cref="HttpClient"/> used by the default <see cref="ISendGridClient"/>.
    /// </summary>
    public const string HttpClientName = "SendGrid";

    /// <summary>
    /// The default base address of the SendGrid API.
    /// </summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.sendgrid.com/");

    private const string MailSendPath = "v3/mail/send";
    private const string MessageIdHeader = "X-Message-Id";

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendGridClient"/> class.
    /// </summary>
    /// <param name="httpClient">The <see cref="HttpClient"/> used to send requests.</param>
    /// <param name="apiKey">The SendGrid API key used to authenticate requests.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="httpClient"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="apiKey"/> is <see langword="null"/> or white space.</exception>
    public SendGridClient(HttpClient httpClient, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        _httpClient = httpClient;
        _apiKey = apiKey;
    }

    /// <inheritdoc />
    public async Task<MailSendResponse> SendEmail(
        MailSendRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var baseAddress = _httpClient.BaseAddress ?? DefaultBaseAddress;
        var requestUri = new Uri(baseAddress, MailSendPath);

        using var content = JsonContent.Create(request, SendGridJsonContext.Default.MailSendRequest);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri);

        httpRequest.Content = content;
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var httpResponse = await _httpClient
            .SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);

        var messageId = httpResponse.Headers.TryGetValues(MessageIdHeader, out var values)
            ? values.FirstOrDefault()
            : null;

        var body = await httpResponse.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrEmpty(body))
            body = null;

        var error = httpResponse.IsSuccessStatusCode
            ? null
            : ParseError(body);

        return new MailSendResponse
        {
            StatusCode = httpResponse.StatusCode,
            MessageId = messageId,
            Body = body,
            Error = error,
        };
    }

    private static ErrorResponse? ParseError(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            return JsonSerializer.Deserialize(body, SendGridJsonContext.Default.ErrorResponse);
        }
        catch (JsonException)
        {
            // not every failure, such as a proxy error page, returns a JSON body
            return null;
        }
    }
}
