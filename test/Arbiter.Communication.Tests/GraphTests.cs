using Arbiter.Communication.Email;
using Arbiter.Communication.Graph;
using Arbiter.Communication.Tests.Models;
using Arbiter.Communication.Tests.Templates;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Communication.Tests;

public class GraphTests
{
    [ClassDataSource<GraphApplication>(Shared = SharedType.PerAssembly)]
    public required GraphApplication Application { get; init; }

    public IServiceProvider Services => Application.Services;

    [Test]
    [Category("LocalOnly")]
    public async Task SendPasswordResetTest()
    {
        var configuration = Services.GetRequiredService<IConfiguration>();

        // dotnet user-secrets set "Email:RecipientAddress" "<Recipient Address>" --id "9a61b9e0-1c1b-4d1d-ae0d-8f6520e96158"
        // dotnet user-secrets set "Email:RecipientName" "<Recipient Name>" --id "9a61b9e0-1c1b-4d1d-ae0d-8f6520e96158"
        configuration.GetSecretOrSkip("Email:TenantId");
        configuration.GetSecretOrSkip("Email:ClientId");
        configuration.GetSecretOrSkip("Email:ServiceKey");
        var recipientAddress = configuration.GetSecretOrSkip("Email:RecipientAddress");
        var recipientName = configuration.GetSecretOrSkip("Email:RecipientName");

        var templateService = Services.GetRequiredService<IEmailTemplateService>();
        templateService.Should().NotBeNull();

        var deliveryService = Services.GetRequiredService<IEmailDeliveryService>();
        deliveryService.Should().NotBeNull();

        var graphDeliveryService = deliveryService as GraphEmailDeliverService;
        graphDeliveryService.Should().NotBeNull();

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

        // Email:FromAddress must be a user or shared mailbox in the tenant, not an alias or distribution group
        result.Should().NotBeNull();
        result.Successful.Should().BeTrue(result.Exception?.Message ?? result.Message);
    }
}
