using System.Net;
using System.Text;
using System.Text.Json;

using Arbiter.Communication.Email;
using Arbiter.Communication.Twilio;
using Arbiter.Communication.Twilio.Models;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Arbiter.Communication.Tests;

public class SendGridEmailDeliveryServiceTests
{
    [Test]
    public async Task SendEmailPostsToMailSendWithBearerKey()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Accepted);
        handler.ResponseHeaders["X-Message-Id"] = "message-123";

        using var httpClient = new HttpClient(handler);
        var client = new SendGridClient(httpClient, "SG.test");

        var personalization = new Personalization();
        personalization.To.Add(new Twilio.Models.EmailAddress("to@example.com", "To"));

        var request = new MailSendRequest
        {
            From = new Twilio.Models.EmailAddress("sender@example.com"),
            Personalizations = [personalization],
            Content = [new Content(Content.PlainTextType, "Hello")],
        };

        var response = await client.SendEmail(request);

        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        response.MessageId.Should().Be("message-123");
        response.Body.Should().BeNull();
        response.Error.Should().BeNull();

        var captured = handler.Requests.Should().ContainSingle().Subject;
        captured.Method.Should().Be(HttpMethod.Post);
        captured.RequestUri.Should().Be(new Uri("https://api.sendgrid.com/v3/mail/send"));
        captured.Authorization.Should().Be("Bearer SG.test");
        captured.ContentType.Should().Be("application/json");

        using var body = JsonDocument.Parse(captured.Body);
        var root = body.RootElement;
        root.GetProperty("from").GetProperty("email").GetString().Should().Be("sender@example.com");
        root.GetProperty("from").TryGetProperty("name", out _).Should().BeFalse("null values are not serialized");
        root.TryGetProperty("reply_to", out _).Should().BeFalse("null values are not serialized");
        root.GetProperty("personalizations")[0].GetProperty("to")[0].GetProperty("name").GetString().Should().Be("To");
    }

    [Test]
    public async Task SendEmailUsesHttpClientBaseAddress()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Accepted);

        using var httpClient = new HttpClient(handler);
        httpClient.BaseAddress = new Uri("https://api.eu.sendgrid.com/");

        var client = new SendGridClient(httpClient, "SG.test");

        var request = new MailSendRequest { From = new Twilio.Models.EmailAddress("sender@example.com") };

        await client.SendEmail(request);

        handler.Requests.Should().ContainSingle()
            .Which.RequestUri.Should().Be(new Uri("https://api.eu.sendgrid.com/v3/mail/send"));
    }

    [Test]
    public async Task SendEmailParsesErrorResponse()
    {
        const string errorBody = """
            {"errors":[{"message":"The from address does not match a verified Sender Identity.","field":"from","help":null}],"id":"error-1"}
            """;

        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Forbidden, errorBody);

        using var httpClient = new HttpClient(handler);
        var client = new SendGridClient(httpClient, "SG.test");

        var request = new MailSendRequest { From = new Twilio.Models.EmailAddress("sender@example.com") };

        var response = await client.SendEmail(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Body.Should().Be(errorBody);
        response.Error.Should().NotBeNull();
        response.Error!.Id.Should().Be("error-1");

        var error = response.Error.Errors.Should().ContainSingle().Subject;
        error.Field.Should().Be("from");
        error.Message.Should().StartWith("The from address");
    }

    [Test]
    public async Task SendEmailIgnoresNonJsonErrorBody()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.BadGateway, "<html>Bad Gateway</html>");

        using var httpClient = new HttpClient(handler);
        var client = new SendGridClient(httpClient, "SG.test");

        var request = new MailSendRequest { From = new Twilio.Models.EmailAddress("sender@example.com") };

        var response = await client.SendEmail(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.Body.Should().Be("<html>Bad Gateway</html>");
        response.Error.Should().BeNull();
    }

    [Test]
    public void ConstructorRequiresApiKey()
    {
        using var httpClient = new HttpClient();

        var action = () => new SendGridClient(httpClient, " ");

        action.Should().Throw<ArgumentException>();
    }

    [Test]
    public async Task SendConvertsEmailMessage()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);

        var logo = Encoding.UTF8.GetBytes("logo");
        var report = Encoding.UTF8.GetBytes("report");

        var message = EmailBuilder.Create("sender@example.com", "Sender")
            .ReplyTo("reply1@example.com")
            .ReplyTo("reply2@example.com", "Reply Two")
            .To("to@example.com", "To")
            .Cc("cc@example.com")
            .Bcc("bcc@example.com")
            .Subject("Subject")
            .HtmlBody("<p>Html</p>")
            .TextBody("Text")
            .AddHeader("X-Custom", "Value")
            .AddAttachment("logo.png", "image/png", logo, "logo")
            .AddAttachment("report.txt", "text/plain", report)
            .BuildMessage();

        var result = await service.Send(message);

        result.Successful.Should().BeTrue();

        var captured = handler.Requests.Should().ContainSingle().Subject;
        using var body = JsonDocument.Parse(captured.Body);
        var root = body.RootElement;

        root.GetProperty("from").GetProperty("email").GetString().Should().Be("sender@example.com");
        root.GetProperty("from").GetProperty("name").GetString().Should().Be("Sender");
        root.GetProperty("subject").GetString().Should().Be("Subject");

        root.TryGetProperty("reply_to", out _).Should().BeFalse();
        root.GetProperty("reply_to_list").EnumerateArray()
            .Select(e => e.GetProperty("email").GetString())
            .Should().Equal("reply1@example.com", "reply2@example.com");

        root.GetProperty("content").EnumerateArray()
            .Select(e => e.GetProperty("type").GetString())
            .Should().Equal("text/plain", "text/html");

        var personalizations = root.GetProperty("personalizations");
        personalizations.GetArrayLength().Should().Be(1);

        var personalization = personalizations[0];
        personalization.GetProperty("to")[0].GetProperty("email").GetString().Should().Be("to@example.com");
        personalization.GetProperty("cc")[0].GetProperty("email").GetString().Should().Be("cc@example.com");
        personalization.GetProperty("bcc")[0].GetProperty("email").GetString().Should().Be("bcc@example.com");
        personalization.GetProperty("headers").GetProperty("X-Custom").GetString().Should().Be("Value");

        var attachments = root.GetProperty("attachments");
        attachments.GetArrayLength().Should().Be(2);

        var inline = attachments[0];
        inline.GetProperty("filename").GetString().Should().Be("logo.png");
        inline.GetProperty("type").GetString().Should().Be("image/png");
        inline.GetProperty("content").GetString().Should().Be(Convert.ToBase64String(logo));
        inline.GetProperty("disposition").GetString().Should().Be("inline");
        inline.GetProperty("content_id").GetString().Should().Be("logo");

        var attachment = attachments[1];
        attachment.GetProperty("disposition").GetString().Should().Be("attachment");
        attachment.TryGetProperty("content_id", out _).Should().BeFalse();
    }

    [Test]
    public async Task SendUsesSingleReplyToAndPromotesBccWhenNoTo()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);

        var message = EmailBuilder.Create("sender@example.com")
            .ReplyTo("reply@example.com")
            .Bcc("bcc1@example.com")
            .Bcc("bcc2@example.com")
            .Subject("Subject")
            .HtmlBody("<p>Html</p>")
            .BuildMessage();

        var result = await service.Send(message);

        result.Successful.Should().BeTrue();

        var captured = handler.Requests.Should().ContainSingle().Subject;
        using var body = JsonDocument.Parse(captured.Body);
        var root = body.RootElement;

        root.GetProperty("reply_to").GetProperty("email").GetString().Should().Be("reply@example.com");
        root.TryGetProperty("reply_to_list", out _).Should().BeFalse();

        root.GetProperty("content").EnumerateArray()
            .Select(e => e.GetProperty("type").GetString())
            .Should().Equal("text/html");

        var personalization = root.GetProperty("personalizations")[0];
        personalization.GetProperty("to")[0].GetProperty("email").GetString().Should().Be("bcc1@example.com");
        personalization.GetProperty("bcc")[0].GetProperty("email").GetString().Should().Be("bcc2@example.com");
    }

    [Test]
    public async Task SendReturnsFailureForErrorResponse()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Unauthorized, """{"errors":[{"message":"authorization required"}]}""");
        var service = CreateService(handler);

        var message = EmailBuilder.Create("sender@example.com")
            .To("to@example.com")
            .Subject("Subject")
            .HtmlBody("<p>Html</p>")
            .BuildMessage();

        var result = await service.Send(message);

        result.Successful.Should().BeFalse();
        result.Message.Should().Contain("Unauthorized");
    }

    [Test]
    public async Task AddSendGridEmailDeliverUsesNamedHttpClient()
    {
        var handler = new CaptureHttpMessageHandler(HttpStatusCode.Accepted);

        var services = CreateServices();
        services.AddSendGridEmailDeliver(options =>
        {
            options.ServiceKey = "SG.default";
            options.FromAddress = "sender@example.com";
        });
        services.AddHttpClient(SendGridClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);

        await using var serviceProvider = services.BuildServiceProvider();

        serviceProvider.GetRequiredService<ISendGridClient>().Should().BeOfType<SendGridClient>();

        var deliveryService = serviceProvider.GetRequiredService<IEmailDeliveryService>();
        deliveryService.Should().BeOfType<SendGridEmailDeliveryService>();

        var message = EmailBuilder.Create("sender@example.com")
            .To("to@example.com")
            .Subject("Subject")
            .HtmlBody("<p>Html</p>")
            .BuildMessage();

        var result = await deliveryService.Send(message);

        result.Successful.Should().BeTrue();

        var captured = handler.Requests.Should().ContainSingle().Subject;
        captured.RequestUri.Should().Be(new Uri("https://api.sendgrid.com/v3/mail/send"));
        captured.Authorization.Should().Be("Bearer SG.default");
    }

    [Test]
    public async Task AddSendGridEmailDeliverRequiresApiKey()
    {
        var services = CreateServices();
        services.AddSendGridEmailDeliver(options => options.FromAddress = "sender@example.com");

        await using var serviceProvider = services.BuildServiceProvider();

        var action = () => serviceProvider.GetRequiredService<ISendGridClient>();

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("SendGrid API key is not configured*");
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendEmailToSendGridApi()
    {
        var configuration = UserSecrets.TwilioConfiguration;

        // dotnet user-secrets set "Email:ServiceKey" "<SendGrid Api Key>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:FromAddress" "<Sender on a SendGrid authenticated domain>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:RecipientAddress" "<Recipient Address>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:RecipientName" "<Recipient Name>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        var apiKey = configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");
        var fromAddress = configuration.GetSecretOrSkip("Email:FromAddress");
        var fromName = configuration["Email:FromName"];

        using var httpClient = new HttpClient();
        var client = new SendGridClient(httpClient, apiKey);

        var personalization = new Personalization();
        personalization.To.Add(new Twilio.Models.EmailAddress(recipientAddress, recipientName));

        var textContent = new Content(Content.PlainTextType, "SendGrid client integration test.");
        var htmlContent = new Content(Content.HtmlType, "<p>SendGrid client integration test.</p>");

        var request = new MailSendRequest
        {
            From = new Twilio.Models.EmailAddress(fromAddress, fromName),
            Subject = $"{nameof(SendEmailToSendGridApi)} {DateTimeOffset.Now:g}",
            Personalizations = [personalization],
            Content = [textContent, htmlContent],
        };

        var response = await client.SendEmail(request);

        response.Error.Should().BeNull();
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        response.MessageId.Should().NotBeNullOrEmpty();
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendEmailToSendGridApiWithInvalidKeyReturnsError()
    {
        var configuration = UserSecrets.TwilioConfiguration;

        configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var fromAddress = configuration.GetSecretOrSkip("Email:FromAddress");

        using var httpClient = new HttpClient();
        var client = new SendGridClient(httpClient, "SG.invalid-api-key");

        var personalization = new Personalization();
        personalization.To.Add(new Twilio.Models.EmailAddress(recipientAddress));

        var content = new Content(Content.PlainTextType, "SendGrid client integration test.");

        var request = new MailSendRequest
        {
            From = new Twilio.Models.EmailAddress(fromAddress),
            Subject = nameof(SendEmailToSendGridApiWithInvalidKeyReturnsError),
            Personalizations = [personalization],
            Content = [content],
        };

        var response = await client.SendEmail(request);

        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Error.Should().NotBeNull();
        response.Error.Errors.Should().NotBeNullOrEmpty();
        response.Error.Errors.Should().OnlyContain(e => !string.IsNullOrEmpty(e.Message));
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendEmailMessageToSendGridApi()
    {
        var configuration = UserSecrets.TwilioConfiguration;

        var apiKey = configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");
        var fromAddress = configuration.GetSecretOrSkip("Email:FromAddress");
        var fromName = configuration["Email:FromName"];

        using var httpClient = new HttpClient();
        var client = new SendGridClient(httpClient, apiKey);

        var emailConfiguration = new EmailConfiguration
        {
            FromAddress = fromAddress,
            FromName = fromName,
        };
        var options = new TestOptionsMonitor<EmailConfiguration>(emailConfiguration);

        var service = new SendGridEmailDeliveryService(NullLogger<SendGridEmailDeliveryService>.Instance, client, options);

        var report = Encoding.UTF8.GetBytes("SendGrid email delivery service integration test.");

        var message = EmailBuilder.Create(fromAddress, fromName)
            .To(recipientAddress, recipientName)
            .Subject($"{nameof(SendEmailMessageToSendGridApi)} {DateTimeOffset.Now:g}")
            .HtmlBody("<p>SendGrid email delivery service integration test.</p>")
            .TextBody("SendGrid email delivery service integration test.")
            .AddAttachment("report.txt", "text/plain", report)
            .BuildMessage();

        var result = await service.Send(message);

        result.Successful.Should().BeTrue(result.Message);
    }

    private static ServiceCollection CreateServices()
    {
        var configuration = new ConfigurationBuilder().Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();

        return services;
    }

    private static SendGridEmailDeliveryService CreateService(CaptureHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var client = new SendGridClient(httpClient, "SG.test");

        var configuration = new EmailConfiguration { FromAddress = "sender@example.com" };
        var options = new TestOptionsMonitor<EmailConfiguration>(configuration);

        return new SendGridEmailDeliveryService(NullLogger<SendGridEmailDeliveryService>.Instance, client, options);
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

        public Dictionary<string, string> ResponseHeaders { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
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

            foreach (var header in ResponseHeaders)
                response.Headers.TryAddWithoutValidation(header.Key, header.Value);

            return response;
        }
    }
}
