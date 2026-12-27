using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using TestHost.Abstracts;

namespace Arbiter.OpenTelemetry.Monitor.Tests;

public class TestApplication : TestHostApplication
{
    protected override void ConfigureApplication(HostApplicationBuilder builder)
    {
        // dotnet user-secrets set "LogAnalytics:WorkspaceId" "<Workspace Id>" --id "ec6100ae-a782-41b2-a6bf-1001173548df"
        builder.Configuration.AddUserSecrets(UserSecrets.Id);

        builder.Services.AddLogQuery();

        base.ConfigureApplication(builder);
    }
}
