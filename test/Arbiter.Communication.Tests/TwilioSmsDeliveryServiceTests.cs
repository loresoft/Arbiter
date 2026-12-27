using System.Net;

using Arbiter.Communication.Sms;
using Arbiter.Communication.Twilio;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Twilio.Exceptions;
using Twilio.Http;

using TwilioHttpClient = Twilio.Http.HttpClient;

namespace Arbiter.Communication.Tests;

public class TwilioSmsDeliveryServiceTests
{
    private const string MessageCreated = """
        {"sid":"SM00000000000000000000000000000000","status":"queued","num_segments":"2","error_code":null,"error_message":null}
        """;

    [Test]
    public void ConstructorCreatesClientForEachInstance()
    {
        var unitedStates = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"));
        var mexico = CreateService(CreateConfiguration("ACmexico", "mx-auth-token", "+18025550100"));

        unitedStates.Client.AccountSid.Should().Be("ACunitedstates");
        mexico.Client.AccountSid.Should().Be("ACmexico");
        mexico.Client.Should().NotBeSameAs(unitedStates.Client);
    }

    [Test]
    public void ConstructorRequiresCredentials()
    {
        var configuration = new SmsConfiguration { SenderNumber = "+16125550100" };

        var action = () => CreateService(configuration);

        action.Should().Throw<InvalidOperationException>();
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

        var client = TwilioSmsDeliveryService.CreateClient(configuration);

        client.AccountSid.Should().Be("ACmexico");
    }

    [Test]
    public async Task SendUsesClientAccountAndConfiguredSender()
    {
        var httpClient = new FakeTwilioHttpClient(HttpStatusCode.Created, MessageCreated);
        var service = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), httpClient);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeTrue();
        result.Segments.Should().Be(2);

        var request = httpClient.Requests.Should().ContainSingle().Subject;
        request.ConstructUrl().AbsolutePath.Should().EndWith("/Accounts/ACunitedstates/Messages.json");
        request.Username.Should().Be("ACunitedstates");
        request.PostParams.Should().Contain(new KeyValuePair<string, string>("From", "+16125550100"));
        request.PostParams.Should().Contain(new KeyValuePair<string, string>("To", "+16125551234"));
        request.PostParams.Should().Contain(new KeyValuePair<string, string>("Body", "Your code is 123456"));
    }

    [Test]
    public async Task SendUsesEachServicesOwnAccount()
    {
        var unitedStatesHttp = new FakeTwilioHttpClient(HttpStatusCode.Created, MessageCreated);
        var mexicoHttp = new FakeTwilioHttpClient(HttpStatusCode.Created, MessageCreated);

        // with a process wide TwilioClient the last service created would send for both
        var unitedStates = CreateService(CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100"), unitedStatesHttp);
        var mexico = CreateService(CreateConfiguration("ACmexico", "mx-auth-token", "+18025550100"), mexicoHttp);

        await unitedStates.Send(new SmsMessage(string.Empty, "+16125551234", "US message"));
        await mexico.Send(new SmsMessage(string.Empty, "+526125551234", "MX message"));

        var unitedStatesRequest = unitedStatesHttp.Requests.Should().ContainSingle().Subject;
        unitedStatesRequest.ConstructUrl().AbsolutePath.Should().EndWith("/Accounts/ACunitedstates/Messages.json");
        unitedStatesRequest.PostParams.Should().Contain(new KeyValuePair<string, string>("From", "+16125550100"));

        var mexicoRequest = mexicoHttp.Requests.Should().ContainSingle().Subject;
        mexicoRequest.ConstructUrl().AbsolutePath.Should().EndWith("/Accounts/ACmexico/Messages.json");
        mexicoRequest.PostParams.Should().Contain(new KeyValuePair<string, string>("From", "+18025550100"));
    }

    [Test]
    public async Task SendUsesReloadedSenderNumber()
    {
        var httpClient = new FakeTwilioHttpClient(HttpStatusCode.Created, MessageCreated);
        var configuration = CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550100");
        var options = new TestOptionsMonitor<SmsConfiguration>(configuration);

        var client = TwilioSmsDeliveryService.CreateClient(configuration, httpClient);
        var service = new TwilioSmsDeliveryService(NullLogger<TwilioSmsDeliveryService>.Instance, options, client);

        await service.Send(new SmsMessage(string.Empty, "+16125551234", "First message"));

        // simulate a configuration reload
        options.CurrentValue = CreateConfiguration("ACunitedstates", "us-auth-token", "+16125550199");

        await service.Send(new SmsMessage(string.Empty, "+16125551234", "Second message"));

        httpClient.Requests.Should().HaveCount(2);
        httpClient.Requests[0].PostParams.Should().Contain(new KeyValuePair<string, string>("From", "+16125550100"));
        httpClient.Requests[1].PostParams.Should().Contain(new KeyValuePair<string, string>("From", "+16125550199"));
    }

    [Test]
    public async Task SendReturnsFailureWhenTwilioRejectsRequest()
    {
        var httpClient = new FakeTwilioHttpClient(HttpStatusCode.Unauthorized, """{"code":20003,"message":"Authenticate","status":401}""");
        var service = CreateService(CreateConfiguration("ACunitedstates", "bad-auth-token", "+16125550100"), httpClient);

        var result = await service.Send(new SmsMessage(string.Empty, "+16125551234", "Your code is 123456"));

        result.Successful.Should().BeFalse();
        result.Exception.Should().BeOfType<ApiException>();
    }

    private static SmsConfiguration CreateConfiguration(string accountSid, string authToken, string senderNumber) => new()
    {
        UserName = accountSid,
        Password = authToken,
        SenderNumber = senderNumber,
    };

    private static TwilioSmsDeliveryService CreateService(SmsConfiguration configuration)
        => new(NullLogger<TwilioSmsDeliveryService>.Instance, new TestOptionsMonitor<SmsConfiguration>(configuration));

    private static TwilioSmsDeliveryService CreateService(SmsConfiguration configuration, FakeTwilioHttpClient httpClient)
    {
        var client = TwilioSmsDeliveryService.CreateClient(configuration, httpClient);
        return new(NullLogger<TwilioSmsDeliveryService>.Instance, new TestOptionsMonitor<SmsConfiguration>(configuration), client);
    }

    private sealed class FakeTwilioHttpClient(HttpStatusCode statusCode, string content) : TwilioHttpClient
    {
        public List<Request> Requests { get; } = [];

        public override Response MakeRequest(Request request)
        {
            Requests.Add(request);
            LastRequest = request;
            LastResponse = new Response(statusCode, content);
            return LastResponse;
        }

        public override Task<Response> MakeRequestAsync(Request request)
            => Task.FromResult(MakeRequest(request));
    }
}
