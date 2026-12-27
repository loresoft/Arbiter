using System.Net;
using System.Text;

using Arbiter.Communication.Sms;
using Arbiter.Communication.Twilio;
using Arbiter.Communication.Twilio.Models;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Arbiter.Communication.Tests;

public class TwilioSmsDeliveryServiceTests
{
    private const string MessageCreated = """
        {"sid":"SM00000000000000000000000000000000","account_sid":"ACunitedstates","to":"+16125551234","from":"+16125550100","status":"queued","num_segments":"2","error_code":null,"error_message":null}
        """;

    [Test]
    public void CreateClientRequiresCredentials()
    {
        var configuration = new SmsConfiguration { SenderNumber = "+16125550100" };
        using var httpClient = new HttpClient();

        var action = () => TwilioSmsDeliveryService.CreateClient(httpClient, configuration, "MX");

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("Twilio credentials are not configured for 'MX' SMS services*");
    }

    [Test]
    public void CreateClientWithAuthTokenUsesUserNameAsAccount()
    {
        var configuration = CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100");
        using var httpClient = new HttpClient();

        var client = TwilioSmsDeliveryService.CreateClient(httpClient, configuration);

        client.AccountSid.Should().Be("ACunitedstates");
    }

    [Test]
    public void CreateClientWithApiKeyUsesServiceKeyAsAccount()
    {
        var configuration = new SmsConfiguration
        {
            UserName = "SKapikey",
            Password = "api-key-secret",
            ServiceKey = "ACmexico",
            SenderNumber = "+18025550100",
        };
        using var httpClient = new HttpClient();

        var client = TwilioSmsDeliveryService.CreateClient(httpClient, configuration);

        client.AccountSid.Should().Be("ACmexico");
    }

    [Test]
    public async Task SendPostsFormToAccountMessages()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), handler);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeTrue();
        result.Segments.Should().Be(2);

        var request = handler.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be(new Uri("https://api.twilio.com/2010-04-01/Accounts/ACunitedstates/Messages.json"));
        request.Authorization.Should().Be($"Basic {ToBase64("ACunitedstates:us-auth-token")}");
        request.ContentType.Should().Be("application/x-www-form-urlencoded");

        var form = ParseForm(request.Body);
        form.Should().Contain("From", "+16125550100");
        form.Should().Contain("To", "+16125551234");
        form.Should().Contain("Body", "Your code is 123456");
        form.Should().HaveCount(3);
    }

    [Test]
    public async Task SendWithApiKeyAuthenticatesWithApiKeyForAccount()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var configuration = new SmsConfiguration
        {
            UserName = "SKapikey",
            Password = "api-key-secret",
            ServiceKey = "ACmexico",
            SenderNumber = "+18025550100",
        };
        var service = CreateService(configuration, handler);

        await service.Send(new SmsMessage(string.Empty, "+526125551234", "MX message"));

        var request = handler.Requests.Should().ContainSingle().Subject;
        request.RequestUri!.AbsolutePath.Should().Be("/2010-04-01/Accounts/ACmexico/Messages.json");
        request.Authorization.Should().Be($"Basic {ToBase64("SKapikey:api-key-secret")}");
    }

    [Test]
    public async Task SendUsesEachServicesOwnAccount()
    {
        var unitedStatesHandler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var mexicoHandler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);

        var unitedStates = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), unitedStatesHandler);
        var mexico = CreateService(CreateConfiguration("ACmexico", "mx-auth-token", "+18025550100"), mexicoHandler);

        await unitedStates.Send(new SmsMessage(string.Empty, "+16125551234", "US message"));
        await mexico.Send(new SmsMessage(string.Empty, "+526125551234", "MX message"));

        var unitedStatesRequest = unitedStatesHandler.Requests.Should().ContainSingle().Subject;
        unitedStatesRequest.RequestUri!.AbsolutePath.Should().EndWith("/Accounts/ACunitedstates/Messages.json");
        ParseForm(unitedStatesRequest.Body).Should().Contain("From", "+16125550100");

        var mexicoRequest = mexicoHandler.Requests.Should().ContainSingle().Subject;
        mexicoRequest.RequestUri!.AbsolutePath.Should().EndWith("/Accounts/ACmexico/Messages.json");
        ParseForm(mexicoRequest.Body).Should().Contain("From", "+18025550100");
    }

    [Test]
    public async Task SendUsesMessageSenderWhenSet()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), handler);

        await service.Send(new SmsMessage("+16125550111", "+16125551234", "Your code is 123456"));

        var request = handler.Requests.Should().ContainSingle().Subject;
        ParseForm(request.Body).Should().Contain("From", "+16125550111");
    }

    [Test]
    public async Task SendUsesReloadedSenderNumber()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var configuration = CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100");
        var options = new TestOptionsMonitor<SmsConfiguration>(configuration);

        var httpClient = new HttpClient(handler);
        var client = TwilioSmsDeliveryService.CreateClient(httpClient, configuration);
        var service = new TwilioSmsDeliveryService(NullLogger<TwilioSmsDeliveryService>.Instance, client, options);

        await service.Send(new SmsMessage(string.Empty, "+16125551234", "First message"));

        // simulate a configuration reload
        options.CurrentValue = CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550199");

        await service.Send(new SmsMessage(string.Empty, "+16125551234", "Second message"));

        handler.Requests.Should().HaveCount(2);
        ParseForm(handler.Requests[0].Body).Should().Contain("From", "+16125550100");
        ParseForm(handler.Requests[1].Body).Should().Contain("From", "+16125550199");
    }

    [Test]
    public async Task SendCalculatesSegmentsWhenNotReturned()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, """{"sid":"SM00000000000000000000000000000000","status":"queued"}""");
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), handler);
        var message = new string('a', 200);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", message));

        result.Successful.Should().BeTrue();
        result.Segments.Should().Be(SmsSegment.Calculate(message));
    }

    [Test]
    public async Task SendReturnsFailureWhenTwilioRejectsRequest()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Unauthorized, """{"code":20003,"message":"Authenticate","more_info":"https://www.twilio.com/docs/errors/20003","status":401}""");
        var service = CreateService(CreateConfiguration("ACunitedstates", "bad-auth-token", "+16125550100"), handler);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeFalse();
        result.Message.Should().Be("SMS send failed with status Unauthorized: Authenticate");
        result.Exception.Should().BeNull();
    }

    [Test]
    public async Task SendReturnsFailureWhenMessageHasErrorCode()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, """{"sid":"SM00000000000000000000000000000000","status":"failed","error_code":30007,"error_message":"Message filtered"}""");
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), handler);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeFalse();
        result.Message.Should().Be("SMS send failed with status failed");
    }

    [Test]
    public async Task SendReturnsFailureWhenRequestThrows()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated)
        {
            Exception = new HttpRequestException("Connection refused"),
        };
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), handler);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeFalse();
        result.Exception.Should().BeOfType<HttpRequestException>();
    }

    [Test]
    public async Task ClientUsesHttpClientBaseAddress()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Created, MessageCreated);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.dublin.ie1.twilio.com/") };
        var client = new TwilioClient(httpClient, "ACunitedstates", "us-auth-token");
        var request = new MessageCreateRequest
        {
            To = "+16125551234",
            MessagingServiceSid = "MG00000000000000000000000000000000",
            Body = "Your code is 123456",
            StatusCallback = new Uri("https://example.com/status"),
            ValidityPeriod = 600,
        };

        var response = await client.SendMessage(request);

        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Message.Should().NotBeNull();
        response.Message!.Sid.Should().Be("SM00000000000000000000000000000000");
        response.Message.Status.Should().Be("queued");
        response.Error.Should().BeNull();

        var captured = handler.Requests.Should().ContainSingle().Subject;
        captured.RequestUri.Should().Be(new Uri("https://api.dublin.ie1.twilio.com/2010-04-01/Accounts/ACunitedstates/Messages.json"));

        var form = ParseForm(captured.Body);
        form.Should().NotContainKey("From");
        form.Should().Contain("MessagingServiceSid", "MG00000000000000000000000000000000");
        form.Should().Contain("StatusCallback", "https://example.com/status");
        form.Should().Contain("ValidityPeriod", "600");
    }

    [Test]
    public async Task ClientParsesErrorResponse()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.BadRequest, """{"code":21211,"message":"Invalid 'To' Phone Number","more_info":"https://www.twilio.com/docs/errors/21211","status":400}""");
        var httpClient = new HttpClient(handler);
        var client = new TwilioClient(httpClient, "ACunitedstates", "us-auth-token");
        var request = new MessageCreateRequest { To = "invalid", From = "+16125550100", Body = "Hello" };

        var response = await client.SendMessage(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.Message.Should().BeNull();
        response.Error.Should().NotBeNull();
        response.Error!.Code.Should().Be(21211);
        response.Error.Message.Should().Be("Invalid 'To' Phone Number");
        response.Error.Status.Should().Be(400);
        response.Error.MoreInfo.Should().Be("https://www.twilio.com/docs/errors/21211");
    }

    [Test]
    public async Task ClientIgnoresNonJsonErrorBody()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.BadGateway, "<html>Bad Gateway</html>");
        var httpClient = new HttpClient(handler);
        var client = new TwilioClient(httpClient, "ACunitedstates", "us-auth-token");
        var request = new MessageCreateRequest { To = "+16125551234", From = "+16125550100", Body = "Hello" };

        var response = await client.SendMessage(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.Error.Should().BeNull();
        response.Body.Should().Be("<html>Bad Gateway</html>");
    }

    [Test]
    public void AddTwilioSmsDeliverRegistersClientWithConfiguredAccount()
    {
        var services = CreateServices();
        services.AddTwilioSmsDeliver("ACunitedstates", "us-auth-token");

        using var serviceProvider = services.BuildServiceProvider();

        var service = serviceProvider.GetRequiredService<ISmsDeliveryService>()
            .Should().BeOfType<TwilioSmsDeliveryService>().Subject;

        service.Client.Should().BeOfType<TwilioClient>()
            .Which.AccountSid.Should().Be("ACunitedstates");
    }

    [Test]
    public void AddTwilioSmsDeliverWithoutCredentialsThrowsOnResolve()
    {
        var services = CreateServices();
        services.AddTwilioSmsDeliver();

        using var serviceProvider = services.BuildServiceProvider();

        var action = () => serviceProvider.GetRequiredService<ISmsDeliveryService>();

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("Twilio credentials are not configured for default SMS services*");
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendMessageToTwilioApi()
    {
        var smsConfiguration = GetSmsConfigurationOrSkip();

        // dotnet user-secrets set "Sms:RecipientNumber" "<Recipient Number>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        var recipient = UserSecrets.TwilioConfiguration.GetSecretOrSkip("Sms:RecipientNumber");

        using var httpClient = new HttpClient();
        var client = TwilioSmsDeliveryService.CreateClient(httpClient, smsConfiguration);

        var request = new MessageCreateRequest
        {
            To = recipient,
            From = smsConfiguration.SenderNumber,
            Body = $"Twilio client integration test {DateTimeOffset.Now:g}",
        };

        var response = await client.SendMessage(request);

        response.Error.Should().BeNull();
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        response.Message.Should().NotBeNull();
        response.Message.Sid.Should().StartWith("SM");
        response.Message.To.Should().Be(recipient);
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendMessageToTwilioApiWithInvalidCredentialsReturnsError()
    {
        var smsConfiguration = GetSmsConfigurationOrSkip();
        var recipient = UserSecrets.TwilioConfiguration.GetSecretOrSkip("Sms:RecipientNumber");

        smsConfiguration.Password = "invalid-password";

        using var httpClient = new HttpClient();
        var client = TwilioSmsDeliveryService.CreateClient(httpClient, smsConfiguration);

        var request = new MessageCreateRequest
        {
            To = recipient,
            From = smsConfiguration.SenderNumber,
            Body = nameof(SendMessageToTwilioApiWithInvalidCredentialsReturnsError),
        };

        var response = await client.SendMessage(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Message.Should().BeNull();
        response.Error.Should().NotBeNull();
        response.Error.Status.Should().Be(401);
        response.Error.Code.Should().NotBeNull("Twilio returns 20003 for auth tokens and 70051 for API keys");
        response.Error.Message.Should().NotBeNullOrEmpty();
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendSmsMessageToTwilioApi()
    {
        var smsConfiguration = GetSmsConfigurationOrSkip();
        var recipient = UserSecrets.TwilioConfiguration.GetSecretOrSkip("Sms:RecipientNumber");

        using var httpClient = new HttpClient();
        var client = TwilioSmsDeliveryService.CreateClient(httpClient, smsConfiguration);
        var options = new TestOptionsMonitor<SmsConfiguration>(smsConfiguration);

        var service = new TwilioSmsDeliveryService(NullLogger<TwilioSmsDeliveryService>.Instance, client, options);

        var message = new SmsMessage(string.Empty, recipient, $"Twilio SMS delivery service integration test {DateTimeOffset.Now:g}");

        var result = await service.Send(message);

        result.Successful.Should().BeTrue(result.Message);
        result.Segments.Should().BeGreaterThan(0);
    }

    private static SmsConfiguration GetSmsConfigurationOrSkip()
    {
        var configuration = UserSecrets.TwilioConfiguration;

        // Auth Token: UserName = Account SID, Password = Auth Token
        // API Key: UserName = API Key SID, Password = API Key Secret, ServiceKey = Account SID
        var userName = configuration.GetSecretOrSkip("Sms:UserName");
        var password = configuration.GetSecretOrSkip("Sms:Password");
        var senderNumber = configuration.GetSecretOrSkip("Sms:SenderNumber");
        var serviceKey = configuration["Sms:ServiceKey"];

        return new SmsConfiguration
        {
            UserName = userName,
            Password = password,
            ServiceKey = UserSecrets.IsMissing(serviceKey) ? null : serviceKey,
            SenderNumber = senderNumber,
        };
    }

    private static SmsConfiguration CreateConfiguration(string accountSid, string authToken, string senderNumber) => new()
    {
        UserName = accountSid,
        Password = authToken,
        SenderNumber = senderNumber,
    };

    private static TwilioSmsDeliveryService CreateService(SmsConfiguration configuration, CaptureHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var client = TwilioSmsDeliveryService.CreateClient(httpClient, configuration);
        var options = new TestOptionsMonitor<SmsConfiguration>(configuration);

        return new TwilioSmsDeliveryService(NullLogger<TwilioSmsDeliveryService>.Instance, client, options);
    }

    private static ServiceCollection CreateServices()
    {
        var configuration = new ConfigurationBuilder().Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();

        return services;
    }

    private static string ToBase64(string value)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));

    private static Dictionary<string, string> ParseForm(string body)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;
            form[key] = value;
        }

        return form;
    }

    private sealed record CapturedRequest(
        HttpMethod Method,
        Uri? RequestUri,
        string? Authorization,
        string? ContentType,
        string Body);

    private sealed class CaptureHttpMessageHandler(HttpStatusCode statusCode, string? responseBody = null) : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        public Exception? Exception { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Exception is not null)
                throw Exception;

            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            var captured = new CapturedRequest(
                Method: request.Method,
                RequestUri: request.RequestUri,
                Authorization: request.Headers.Authorization?.ToString(),
                ContentType: request.Content?.Headers.ContentType?.MediaType,
                Body: body);

            Requests.Add(captured);

            var response = new HttpResponseMessage(statusCode);
            if (responseBody is not null)
                response.Content = new StringContent(responseBody, Encoding.UTF8, "application/json");

            return response;
        }
    }
}
