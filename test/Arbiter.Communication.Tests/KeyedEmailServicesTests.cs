using System.Net;
using System.Text.Json;

using Arbiter.Communication.Email;
using Arbiter.Communication.Tests.Models;
using Arbiter.Communication.Tests.Templates;
using Arbiter.Communication.Twilio;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Tests;

public class KeyedEmailServicesTests
{
    private const string SalesAddress = "sales@example.com";
    private const string SupportAddress = "support@example.com";

    [Test]
    public void AddKeyedSendGridEmailDeliverRegistersServicesForEachKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedSendGridEmailDeliver("Sales")
            .AddKeyedSendGridEmailDeliver("Support"));

        var sales = serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales");
        var support = serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Support");

        sales.Should().BeOfType<SendGridEmailDeliveryService>();
        support.Should().BeOfType<SendGridEmailDeliveryService>();
        support.Should().NotBeSameAs(sales);

        var salesTemplate = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Sales");
        var supportTemplate = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Support");

        salesTemplate.Should().BeOfType<EmailTemplateService>();
        supportTemplate.Should().BeOfType<EmailTemplateService>();
        supportTemplate.Should().NotBeSameAs(salesTemplate);

        serviceProvider.GetRequiredKeyedService<ISendGridClient>("Sales").Should().BeOfType<SendGridClient>();

        // registered as singletons
        serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Sales").Should().BeSameAs(salesTemplate);
        serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales").Should().BeSameAs(sales);
    }

    [Test]
    public void AddKeyedSmtpEmailDeliverRegistersServicesForEachKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedSmtpEmailDeliver("Sales")
            .AddKeyedSmtpEmailDeliver("Support"));

        var sales = serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales");
        var support = serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Support");

        sales.Should().BeOfType<SmtpEmailDeliveryService>();
        support.Should().BeOfType<SmtpEmailDeliveryService>();
        support.Should().NotBeSameAs(sales);

        var salesTemplate = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Sales");
        var supportTemplate = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Support");

        salesTemplate.Should().BeOfType<EmailTemplateService>();
        supportTemplate.Should().BeOfType<EmailTemplateService>();
        supportTemplate.Should().NotBeSameAs(salesTemplate);

        serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales").Should().BeSameAs(sales);

        var options = serviceProvider.GetRequiredService<IOptionsMonitor<EmailConfiguration>>();
        options.Get("Sales").FromAddress.Should().Be(SalesAddress);
        options.Get("Support").FromAddress.Should().Be(SupportAddress);
    }

    [Test]
    public void AddKeyedEmailServicesBindsConfigurationForEachKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedSendGridEmailDeliver("Sales")
            .AddKeyedSendGridEmailDeliver("Support"));

        var options = serviceProvider.GetRequiredService<IOptionsMonitor<EmailConfiguration>>();

        var sales = options.Get("Sales");
        sales.FromAddress.Should().Be(SalesAddress);
        sales.FromName.Should().Be("Sales Team");
        sales.ServiceKey.Should().Be("SG.sales");

        var support = options.Get("Support");
        support.FromAddress.Should().Be(SupportAddress);
        support.FromName.Should().Be("Support Team");
        support.ServiceKey.Should().Be("SG.support");
    }

    [Test]
    public async Task KeyedSendGridSendsWithKeyedApiKeyAndSender()
    {
        var salesHandler = new CaptureHttpMessageHandler();
        var supportHandler = new CaptureHttpMessageHandler();

        using var serviceProvider = CreateServices(services =>
        {
            services
                .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
                .AddKeyedSendGridEmailDeliver("Sales")
                .AddKeyedSendGridEmailDeliver("Support");

            services.AddHttpClient("SendGrid:Sales").ConfigurePrimaryHttpMessageHandler(() => salesHandler);
            services.AddHttpClient("SendGrid:Support").ConfigurePrimaryHttpMessageHandler(() => supportHandler);
        });

        var templateService = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Support");
        var recipients = EmailBuilder.Create()
            .To("customer@example.com", "Customer")
            .BuildRecipients();

        var result = await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        result.Successful.Should().BeTrue();
        salesHandler.Requests.Should().BeEmpty();

        var request = supportHandler.Requests.Should().ContainSingle().Subject;
        request.Authorization.Should().Be("Bearer SG.support");

        using var body = JsonDocument.Parse(request.Body);
        var from = body.RootElement.GetProperty("from");
        from.GetProperty("email").GetString().Should().Be(SupportAddress);
        from.GetProperty("name").GetString().Should().Be("Support Team");
    }

    [Test]
    public async Task KeyedTemplateServiceSendsWithKeyedDeliveryAndSender()
    {
        var salesDelivery = new MemoryEmailDeliverService();
        var supportDelivery = new MemoryEmailDeliverService();

        using var serviceProvider = CreateServices(services => services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddKeyedEmailDelivery("Sales", (_, _, _) => salesDelivery)
            .AddKeyedEmailDelivery("Support", (_, _, _) => supportDelivery, options => options.FromAddress = "help@example.com"));

        var templateService = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Support");
        var recipients = EmailBuilder.Create()
            .To("customer@example.com", "Customer")
            .BuildRecipients();

        var result = await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        result.Successful.Should().BeTrue();
        salesDelivery.Messages.Should().BeEmpty();

        var message = supportDelivery.Messages.Should().ContainSingle().Subject;
        message.Senders.From.Address.Should().Be("help@example.com");
        message.Recipients.To.Should().ContainSingle().Which.Address.Should().Be("customer@example.com");
        message.Content.Subject.Should().Be("Reset Password for Arbiter");

        var options = serviceProvider.GetRequiredService<IOptionsMonitor<EmailConfiguration>>();
        options.Get("Sales").FromAddress.Should().Be(SalesAddress);
    }

    [Test]
    public void KeyedEmailDeliveryFactoryReceivesKeyAsOptionsName()
    {
        string? factoryOptionsName = null;
        IOptionsMonitor<EmailConfiguration>? factoryOptions = null;

        using var serviceProvider = CreateServices(services => services
            .AddKeyedEmailDelivery("Sales", (_, options, optionsName) =>
            {
                factoryOptions = options;
                factoryOptionsName = optionsName;
                return new MemoryEmailDeliverService();
            }));

        serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales");

        factoryOptionsName.Should().Be("Sales");
        factoryOptions.Should().BeSameAs(serviceProvider.GetRequiredService<IOptionsMonitor<EmailConfiguration>>());
        factoryOptions!.Get(factoryOptionsName).FromAddress.Should().Be(SalesAddress);
    }

    [Test]
    public async Task KeyedTemplateServiceUsesReloadedConfiguration()
    {
        var salesDelivery = new MemoryEmailDeliverService();

        using var serviceProvider = CreateServices(services => services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddKeyedEmailDelivery("Sales", (_, _, _) => salesDelivery));

        var templateService = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Sales");
        var recipients = EmailBuilder.Create()
            .To("customer@example.com", "Customer")
            .BuildRecipients();

        await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        var configuration = (IConfigurationRoot)serviceProvider.GetRequiredService<IConfiguration>();
        configuration["Email:Sales:FromAddress"] = "orders@example.com";
        configuration["Email:Sales:SubjectPrefix"] = "[TEST]";
        configuration.Reload();

        await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        salesDelivery.Messages.Select(m => m.Senders.From.Address).Should().Equal(SalesAddress, "orders@example.com");
        salesDelivery.Messages.Select(m => m.Content.Subject).Should().Equal("Reset Password for Arbiter", "[TEST] Reset Password for Arbiter");
    }

    [Test]
    public async Task DefaultTemplateServiceUsesReloadedConfiguration()
    {
        using var serviceProvider = CreateServices(services => services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddEmailDelivery<MemoryEmailDeliverService>());

        var configuration = (IConfigurationRoot)serviceProvider.GetRequiredService<IConfiguration>();
        configuration["Email:FromAddress"] = "default@example.com";
        configuration.Reload();

        var templateService = serviceProvider.GetRequiredService<IEmailTemplateService>();
        var delivery = serviceProvider.GetRequiredService<MemoryEmailDeliverService>();
        var recipients = EmailBuilder.Create()
            .To("customer@example.com", "Customer")
            .BuildRecipients();

        await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        configuration["Email:FromAddress"] = "reloaded@example.com";
        configuration.Reload();

        await templateService.Send(TemplateNames.ResetPasswordEmail, CreateResetPasswordEmail(), recipients);

        delivery.Messages.Select(m => m.Senders.From.Address).Should().Equal("default@example.com", "reloaded@example.com");
    }

    [Test]
    public void AddKeyedSendGridEmailDeliverRequiresApiKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedSendGridEmailDeliver("Marketing", options => options.FromAddress = "marketing@example.com"));

        var action = () => serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Marketing");

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("SendGrid API key is not configured for 'Marketing'*");
    }

    [Test]
    public void KeyedServicesDoNotReplaceDefaultServices()
    {
        using var serviceProvider = CreateServices(services => services
            .AddEmailDelivery<MemoryEmailDeliverService>(options => options.FromAddress = "default@example.com")
            .AddKeyedSendGridEmailDeliver("Sales"));

        serviceProvider.GetRequiredService<IEmailDeliveryService>().Should().BeOfType<MemoryEmailDeliverService>();
        serviceProvider.GetRequiredService<IOptions<EmailConfiguration>>().Value.FromAddress.Should().Be("default@example.com");

        var defaultTemplate = serviceProvider.GetRequiredService<IEmailTemplateService>();
        var salesTemplate = serviceProvider.GetRequiredKeyedService<IEmailTemplateService>("Sales");
        salesTemplate.Should().NotBeSameAs(defaultTemplate);

        serviceProvider.GetRequiredKeyedService<IEmailDeliveryService>("Sales").Should().BeOfType<SendGridEmailDeliveryService>();
    }

    private static ResetPasswordEmail CreateResetPasswordEmail() => new()
    {
        ProductName = "Arbiter",
        CompanyName = "Arbiter Inc.",
        Link = "https://example.com/reset-password?token=12345",
    };

    private static ServiceProvider CreateServices(Action<IServiceCollection> configure)
    {
        var configurationValues = new Dictionary<string, string?>
        {
            ["Email:Sales:FromAddress"] = SalesAddress,
            ["Email:Sales:FromName"] = "Sales Team",
            ["Email:Sales:ServiceKey"] = "SG.sales",
            ["Email:Support:FromAddress"] = SupportAddress,
            ["Email:Support:FromName"] = "Support Team",
            ["Email:Support:ServiceKey"] = "SG.support",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configurationValues)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();

        configure(services);

        var providerOptions = new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true };
        return services.BuildServiceProvider(providerOptions);
    }

    private sealed record CapturedRequest(Uri? RequestUri, string? Authorization, string Body);

    private sealed class CaptureHttpMessageHandler : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(new CapturedRequest(request.RequestUri, request.Headers.Authorization?.ToString(), body));

            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
