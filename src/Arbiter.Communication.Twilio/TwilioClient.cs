using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Arbiter.Communication.Twilio.Models;

namespace Arbiter.Communication.Twilio;

/// <summary>
/// A client for sending SMS messages with the Twilio Programmable Messaging API.
/// </summary>
/// <remarks>
/// <para>
/// Requests are sent to the <see cref="HttpClient.BaseAddress"/> of the <see cref="HttpClient"/>, or
/// <see cref="DefaultBaseAddress"/> when not set. The credentials are sent per request, so the <see cref="HttpClient"/> can be shared.
/// </para>
/// <para>
/// Auth Token: <c>username</c> = Account SID, <c>password</c> = Auth Token.
/// API Key: <c>username</c> = API Key SID, <c>password</c> = API Key Secret, <c>accountSid</c> = Account SID.
/// </para>
/// </remarks>
public class TwilioClient : ITwilioClient
{
    /// <summary>
    /// The name of the <see cref="HttpClient"/> used by the default <see cref="ITwilioClient"/>.
    /// </summary>
    public const string HttpClientName = "Twilio";

    /// <summary>
    /// The default base address of the Twilio API.
    /// </summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.twilio.com/");

    private readonly HttpClient _httpClient;
    private readonly string _credentials;
    private readonly string _messagesPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwilioClient"/> class.
    /// </summary>
    /// <param name="httpClient">The <see cref="HttpClient"/> used to send requests.</param>
    /// <param name="username">The Account SID, or the API Key SID when authenticating with an API key.</param>
    /// <param name="password">The Auth Token, or the API Key Secret when authenticating with an API key.</param>
    /// <param name="accountSid">
    /// The SID of the account sending messages; <see langword="null"/> to use <paramref name="username"/>.
    /// Required when authenticating with an API key.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="httpClient"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="username"/> or <paramref name="password"/> is <see langword="null"/> or white space.</exception>
    public TwilioClient(HttpClient httpClient, string username, string password, string? accountSid = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        _httpClient = httpClient;
        _credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));

        AccountSid = string.IsNullOrWhiteSpace(accountSid) ? username : accountSid;
        _messagesPath = $"2010-04-01/Accounts/{Uri.EscapeDataString(AccountSid)}/Messages.json";
    }

    /// <summary>
    /// Gets the SID of the account sending messages.
    /// </summary>
    public string AccountSid { get; }

    /// <inheritdoc />
    public async Task<MessageCreateResponse> SendMessage(
        MessageCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var baseAddress = _httpClient.BaseAddress ?? DefaultBaseAddress;
        var requestUri = new Uri(baseAddress, _messagesPath);
        var fields = request.ToFormFields();

        using var content = new FormUrlEncodedContent(fields);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri);

        httpRequest.Content = content;
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Basic", _credentials);

        using var httpResponse = await _httpClient
            .SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);

        var body = await httpResponse.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrEmpty(body))
            body = null;

        if (httpResponse.IsSuccessStatusCode)
        {
            return new MessageCreateResponse
            {
                StatusCode = httpResponse.StatusCode,
                Body = body,
                Message = Parse(body, TwilioJsonContext.Default.MessageResource),
            };
        }

        return new MessageCreateResponse
        {
            StatusCode = httpResponse.StatusCode,
            Body = body,
            Error = Parse(body, TwilioJsonContext.Default.TwilioErrorResponse),
        };
    }

    private static T? Parse<T>(string? body, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            return JsonSerializer.Deserialize(body, typeInfo);
        }
        catch (JsonException)
        {
            // not every response, such as a proxy error page, has a JSON body
            return null;
        }
    }
}
