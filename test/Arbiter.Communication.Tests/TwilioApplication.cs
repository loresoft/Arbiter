using Arbiter.Communication.Tests.Templates;
using Arbiter.Communication.Twilio;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using TestHost.Abstracts;

namespace Arbiter.Communication.Tests;

public class TwilioApplication : TestHostApplication
{
    protected override void ConfigureApplication(HostApplicationBuilder builder)
    {
        base.ConfigureApplication(builder);

        // dotnet user-secrets set "Email:ServiceKey" "<SendGrid ApiKey>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Email:FromAddress" "<Sender on a SendGrid authenticated domain>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Sms:SenderNumber" "<Sender Number>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Sms:UserName" "<Twilio API Key SID>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Sms:Password" "<Twilio API Key Secret>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"
        // dotnet user-secrets set "Sms:ServiceKey" "<Twilio Account SID>" --id "5b92be6b-0be6-43cb-a944-709792dbba38"

        // Auth Token: UserName = Account SID, Password = Auth Token
        // API Key: UserName = API Key SID, Password = API Key Secret, ServiceKey = Account SID

        builder.Configuration.AddUserSecrets(UserSecrets.TwilioId);

        builder.Services
            .AddTemplateResourceResolver(TemplateNames.TemplateAssembly, TemplateNames.TemplateResourceFormat)
            .AddSendGridEmailDeliver()
            .AddTwilioSmsDeliver();
    }
}
