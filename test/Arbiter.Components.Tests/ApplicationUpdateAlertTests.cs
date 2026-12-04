using Arbiter.CommandQuery.Options;
using Arbiter.Dispatcher.Client;

using Bunit;
using Bunit.TestDoubles;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Arbiter.Components.Tests;

public class ApplicationUpdateAlertTests
{
    [Test]
    public async Task RendersNothingWhileVersionsMatch()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.0.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>();

        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task RendersAlertWhenServerVersionDiffers()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>();

        await Assert.That(cut.Find("[role=alert]").TextContent).Contains("A new version is available.");
        await Assert.That(cut.Find("button").TextContent).IsEqualTo("Refresh");
    }

    [Test]
    public async Task RendersAlertWhenMismatchIsDetectedAfterRender()
    {
        using var context = CreateContext(out var monitor);

        var cut = context.Render<BrowserApplicationUpdateAlert>();
        await Assert.That(cut.Markup.Trim()).IsEmpty();

        monitor.ReportServerVersion("1.1.0");

        cut.WaitForAssertion(() => cut.Find("[role=alert]"));
    }

    [Test]
    public async Task RendersNothingOutsideTheBrowser()
    {
        // in Interactive Server rendering a refresh does not load new code
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<ApplicationUpdateAlert>();

        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task ClassAttributeReplacesDefaultClasses()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>(p => p
            .Add(x => x.Message, "Update ready")
            .AddUnmatched("class", "update-banner"));

        var alert = cut.Find("[role=alert]");
        await Assert.That(alert.ClassName).IsEqualTo("update-banner");
        await Assert.That(alert.TextContent).Contains("Update ready");
    }

    [Test]
    public async Task TemplateReceivesVersions()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>(p => p
            .Add(x => x.ChildContent, update => $"{update.ClientVersion} to {update.ServerVersion}"));

        await Assert.That(cut.Markup.Trim()).IsEqualTo("1.0.0 to 1.1.0");
    }

    [Test]
    public async Task RefreshButtonForcesReload()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>();
        cut.Find("button").Click();

        var navigation = context.Services.GetRequiredService<BunitNavigationManager>();
        await Assert.That(navigation.History.Count).IsEqualTo(1);
        await Assert.That(navigation.History.First().Options.ForceLoad).IsTrue();
    }

    [Test]
    public async Task DisposeUnsubscribesFromMonitor()
    {
        using var context = CreateContext(out var monitor);

        var cut = context.Render<BrowserApplicationUpdateAlert>();
        var renderCount = cut.RenderCount;

        cut.Instance.Dispose();
        monitor.ReportServerVersion("1.1.0");

        // still subscribed, the mismatch would render the component again
        await Assert.That(monitor.IsMismatch).IsTrue();
        await Assert.That(cut.RenderCount).IsEqualTo(renderCount);
    }

    private static BunitContext CreateContext(out ApplicationVersionMonitor monitor)
    {
        var context = new BunitContext();

        monitor = new ApplicationVersionMonitor(Options.Create(new EnvironmentOptions { ApplicationVersion = "1.0.0" }));
        context.Services.AddSingleton(monitor);

        return context;
    }

    // tests run outside the browser, where the alert is not rendered
    public sealed class BrowserApplicationUpdateAlert : ApplicationUpdateAlert
    {
        protected override bool CanRefresh => true;
    }
}
