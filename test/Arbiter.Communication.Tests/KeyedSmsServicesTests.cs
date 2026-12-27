using Arbiter.Communication.Sms;
using Arbiter.Communication.Tests.Models;
using Arbiter.Communication.Tests.Templates;
using Arbiter.Communication.Twilio;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Tests;

public class KeyedSmsServicesTests
{
    private const string UnitedStatesSender = "+16125550100";
    private const string MexicoSender = "+18025550100";

    [Test]
    public void AddKeyedTwilioSmsDeliverRegistersServicesForEachKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedTwilioSmsDeliver("US")
            .AddKeyedTwilioSmsDeliver("MX"));

        var unitedStates = serviceProvider.GetRequiredKeyedService<ISmsDeliveryService>("US")
            .Should().BeOfType<TwilioSmsDeliveryService>().Subject;
        var mexico = serviceProvider.GetRequiredKeyedService<ISmsDeliveryService>("MX")
            .Should().BeOfType<TwilioSmsDeliveryService>().Subject;

        unitedStates.Client.Should().BeOfType<TwilioClient>()
            .Which.AccountSid.Should().Be("ACunitedstates");
        mexico.Client.Should().BeOfType<TwilioClient>()
            .Which.AccountSid.Should().Be("ACmexico");

        // each key resolves its own keyed client
        serviceProvider.GetRequiredKeyedService<ITwilioClient>("MX")
            .Should().BeOfType<TwilioClient>()
            .Which.AccountSid.Should().Be("ACmexico");

        var unitedStatesTemplate = serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("US");
        var mexicoTemplate = serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("MX");

        unitedStatesTemplate.Should().BeOfType<SmsTemplateService>();
        mexicoTemplate.Should().BeOfType<SmsTemplateService>();
        mexicoTemplate.Should().NotBeSameAs(unitedStatesTemplate);

        // registered as singletons
        serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("US").Should().BeSameAs(unitedStatesTemplate);
        serviceProvider.GetRequiredKeyedService<ISmsDeliveryService>("US").Should().BeSameAs(unitedStates);
    }

    [Test]
    public void AddKeyedSmsServicesBindsConfigurationForEachKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedTwilioSmsDeliver("US")
            .AddKeyedTwilioSmsDeliver("MX"));

        var options = serviceProvider.GetRequiredService<IOptionsMonitor<SmsConfiguration>>();

        var unitedStates = options.Get("US");
        unitedStates.SenderNumber.Should().Be(UnitedStatesSender);
        unitedStates.UserName.Should().Be("ACunitedstates");
        unitedStates.Password.Should().Be("us-auth-token");

        var mexico = options.Get("MX");
        mexico.SenderNumber.Should().Be(MexicoSender);
        mexico.UserName.Should().Be("ACmexico");
        mexico.Password.Should().Be("mx-auth-token");
    }

    [Test]
    public void AddKeyedSmsServicesConfigureOptionsAppliesToKey()
    {
        using var serviceProvider = CreateServices(services => services
            .AddKeyedSmsDeliver("US", (_, _, _) => new MemorySmsDeliverService(), options => options.SenderNumber = "+16125550199")
            .AddKeyedSmsDeliver("MX", (_, _, _) => new MemorySmsDeliverService()));

        var options = serviceProvider.GetRequiredService<IOptionsMonitor<SmsConfiguration>>();

        options.Get("US").SenderNumber.Should().Be("+16125550199");
        options.Get("MX").SenderNumber.Should().Be(MexicoSender);
    }

    [Test]
    public async Task KeyedTemplateServiceSendsWithKeyedDeliveryAndSender()
    {
        var unitedStatesDelivery = new MemorySmsDeliverService();
        var mexicoDelivery = new MemorySmsDeliverService();

        using var serviceProvider = CreateServices(services => services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddKeyedSmsDeliver("US", (_, _, _) => unitedStatesDelivery)
            .AddKeyedSmsDeliver("MX", (_, _, _) => mexicoDelivery));

        var templateService = serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("MX");
        var model = new SecurityCodeMessage
        {
            ProductName = "Arbiter",
            Code = "123456"
        };

        var result = await templateService.Send(TemplateNames.VerificationCode, model, "+526125551234");

        result.Successful.Should().BeTrue();
        unitedStatesDelivery.Messages.Should().BeEmpty();

        var message = mexicoDelivery.Messages.Should().ContainSingle().Subject;
        message.Sender.Should().Be(MexicoSender);
        message.Recipient.Should().Be("+526125551234");
        message.Message.Should().Be("Your verification code for Arbiter is 123456.");
    }

    [Test]
    public async Task KeyedTemplateServiceUsesReloadedSenderNumber()
    {
        var mexicoDelivery = new MemorySmsDeliverService();

        using var serviceProvider = CreateServices(services => services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddKeyedSmsDeliver("MX", (_, _, _) => mexicoDelivery));

        var templateService = serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("MX");
        var model = new SecurityCodeMessage
        {
            ProductName = "Arbiter",
            Code = "123456"
        };

        await templateService.Send(TemplateNames.VerificationCode, model, "+526125551234");

        var configuration = (IConfigurationRoot)serviceProvider.GetRequiredService<IConfiguration>();
        configuration["Sms:MX:SenderNumber"] = "+18025550199";
        configuration.Reload();

        await templateService.Send(TemplateNames.VerificationCode, model, "+526125551234");

        mexicoDelivery.Messages.Select(m => m.Sender).Should().Equal(MexicoSender, "+18025550199");
    }

    [Test]
    public void KeyedServicesDoNotReplaceDefaultServices()
    {
        using var serviceProvider = CreateServices(services => services
            .AddSmsDelivery<MemorySmsDeliverService>(options => options.SenderNumber = "+18885551212")
            .AddKeyedTwilioSmsDeliver("MX"));

        serviceProvider.GetRequiredService<ISmsDeliveryService>().Should().BeOfType<MemorySmsDeliverService>();
        serviceProvider.GetRequiredService<IOptions<SmsConfiguration>>().Value.SenderNumber.Should().Be("+18885551212");

        var defaultTemplate = serviceProvider.GetRequiredService<ISmsTemplateService>();
        var mexicoTemplate = serviceProvider.GetRequiredKeyedService<ISmsTemplateService>("MX");
        mexicoTemplate.Should().NotBeSameAs(defaultTemplate);

        serviceProvider.GetRequiredKeyedService<ISmsDeliveryService>("MX").Should().BeOfType<TwilioSmsDeliveryService>();
    }

    private static ServiceProvider CreateServices(Action<IServiceCollection> configure)
    {
        var configurationValues = new Dictionary<string, string?>
        {
            ["Sms:US:SenderNumber"] = UnitedStatesSender,
            ["Sms:US:UserName"] = "ACunitedstates",
            ["Sms:US:Password"] = "us-auth-token",
            ["Sms:MX:SenderNumber"] = MexicoSender,
            ["Sms:MX:UserName"] = "ACmexico",
            ["Sms:MX:Password"] = "mx-auth-token",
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
}
