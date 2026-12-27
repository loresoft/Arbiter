using Arbiter.Communication.Email;
using Arbiter.Communication.Sms;
using Arbiter.Communication.Tests.Models;
using Arbiter.Communication.Tests.Templates;
using Arbiter.Communication.Twilio;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Communication.Tests;

public class TwilioTests
{
    [ClassDataSource<TwilioApplication>(Shared = SharedType.PerAssembly)]
    public required TwilioApplication Application { get; init; }

    public IServiceProvider Services => Application.Services;

    [Test]
    [Category("LocalOnly")]
    public async Task SendPasswordResetTest()
    {
        var configuration = Services.GetRequiredService<IConfiguration>();

        // dotnet user-secrets set "Email:RecipientAddress" "<Recipient Address>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:RecipientName" "<Recipient Name>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");

        var templateService = Services.GetRequiredService<IEmailTemplateService>();
        templateService.Should().NotBeNull();

        var deliveryService = Services.GetRequiredService<IEmailDeliveryService>();
        deliveryService.Should().NotBeNull();

        var sendGridDeliveryService = deliveryService as SendGridEmailDeliveryService;
        sendGridDeliveryService.Should().NotBeNull();

        var emailModel = new ResetPasswordEmail
        {
            ProductName = "Arbiter",
            CompanyName = "Arbiter Inc.",
            Link = "https://example.com/reset-password?token=12345"
        };

        var recipients = EmailBuilder.Create()
            .To(recipientAddress, recipientName)
            .BuildRecipients();

        recipients.Should().NotBeNull();
        recipients.To.Should().NotBeEmpty();
        recipients.To[0].Address.Should().Be(recipientAddress);

        var result = await templateService.Send(TemplateNames.ResetPasswordEmail, emailModel, recipients);

        result.Should().NotBeNull();
        result.Successful.Should().BeTrue();
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendPasswordResetBccTest()
    {
        var configuration = Services.GetRequiredService<IConfiguration>();

        // dotnet user-secrets set "Email:RecipientAddress" "<Recipient Address>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:RecipientName" "<Recipient Name>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");

        var templateService = Services.GetRequiredService<IEmailTemplateService>();
        templateService.Should().NotBeNull();

        var deliveryService = Services.GetRequiredService<IEmailDeliveryService>();
        deliveryService.Should().NotBeNull();

        var sendGridDeliveryService = deliveryService as SendGridEmailDeliveryService;
        sendGridDeliveryService.Should().NotBeNull();

        var emailModel = new ResetPasswordEmail
        {
            ProductName = "Arbiter",
            CompanyName = "Arbiter Inc.",
            Link = "https://example.com/reset-password?token=12345"
        };

        var recipients = EmailBuilder.Create()
            .Bcc(recipientAddress, recipientName)
            .BuildRecipients();

        recipients.Should().NotBeNull();
        recipients.Bcc.Should().NotBeEmpty();
        recipients.Bcc[0].Address.Should().Be(recipientAddress);

        var result = await templateService.Send(TemplateNames.ResetPasswordEmail, emailModel, recipients);

        result.Should().NotBeNull();
        result.Successful.Should().BeTrue();
    }

    [Test]
    [Category("LocalOnly")]
    public async Task SendVerificationCodeTest()
    {
        var configuration = Services.GetRequiredService<IConfiguration>();

        // dotnet user-secrets set "Sms:RecipientNumber" "<Recipient Number>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        configuration.GetSecretOrSkip("Sms:UserName");
        configuration.GetSecretOrSkip("Sms:Password");
        var recipient = configuration.GetSecretOrSkip("Sms:RecipientNumber");

        var templateService = Services.GetRequiredService<ISmsTemplateService>();
        templateService.Should().NotBeNull();

        var deliveryService = Services.GetRequiredService<ISmsDeliveryService>();
        deliveryService.Should().NotBeNull();

        var twilioDeliveryService = deliveryService as TwilioSmsDeliveryService;
        twilioDeliveryService.Should().NotBeNull();

        var securityCodeMessage = new SecurityCodeMessage
        {
            ProductName = "Arbiter",
            Code = "123456"
        };

        var result = await templateService.Send(TemplateNames.VerificationCode, securityCodeMessage, recipient);

        result.Should().NotBeNull();
        result.Successful.Should().BeTrue();
    }

}
