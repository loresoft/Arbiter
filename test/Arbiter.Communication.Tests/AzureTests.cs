using Arbiter.Communication.Azure;
using Arbiter.Communication.Email;
using Arbiter.Communication.Tests.Models;
using Arbiter.Communication.Tests.Templates;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Communication.Tests;

public class AzureTests
{
    [ClassDataSource<AzureApplication>(Shared = SharedType.PerAssembly)]
    public required AzureApplication Application { get; init; }

    public IServiceProvider Services => Application.Services;

    [Test]
    [Category("LocalOnly")]
    public async Task SendPasswordResetTest()
    {
        var configuration = Services.GetRequiredService<IConfiguration>();

        // dotnet user-secrets set "Email:RecipientAddress" "<Recipient Address>" --id "124f13a8-a53b-4af2-accc-6407ba0340e2"
        // dotnet user-secrets set "Email:RecipientName" "<Recipient Name>" --id "124f13a8-a53b-4af2-accc-6407ba0340e2"
        configuration.GetSecretOrSkip("ConnectionStrings:ArbiterCommunication");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");

        var templateService = Services.GetRequiredService<IEmailTemplateService>();
        templateService.Should().NotBeNull();

        var deliveryService = Services.GetRequiredService<IEmailDeliveryService>();
        deliveryService.Should().NotBeNull();

        var sendGridDeliveryService = deliveryService as AzureEmailDeliveryService;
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
}
