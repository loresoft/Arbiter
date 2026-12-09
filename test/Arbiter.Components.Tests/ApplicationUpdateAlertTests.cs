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
    public async Task RendersPillWhenServerVersionDiffers()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>();

        var pill = cut.Find("button");
        await Assert.That(pill.ClassName).IsEqualTo("arbiter-update-pill");
        await Assert.That(pill.GetAttribute("type")).IsEqualTo("button");
        await Assert.That(pill.GetAttribute("title")).IsEqualTo("A new version of the application is available. Refresh the page to update.");
        await Assert.That(pill.FirstElementChild!.LocalName).IsEqualTo("svg");
        await Assert.That(pill.TextContent.Trim()).IsEqualTo("Update Available");
        await Assert.That(pill.HasAttribute("aria-label")).IsFalse();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("  ")]
    public async Task RendersIconOnlyWhenMessageIsEmpty(string? message)
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>(p => p
            .Add(x => x.Message, message)
            .Add(x => x.Title, "Version 1.1.0 is ready"));

        var pill = cut.Find("button");
        await Assert.That(pill.ClassName).IsEqualTo("arbiter-update-pill arbiter-update-pill-icon-only");
        await Assert.That(pill.GetAttribute("aria-label")).IsEqualTo("Version 1.1.0 is ready");
        await Assert.That(pill.QuerySelector(".arbiter-update-pill-message")).IsNull();
        await Assert.That(pill.QuerySelector("svg")).IsNotNull();
        await Assert.That(pill.TextContent.Trim()).IsEmpty();
    }

    [Test]
    public async Task RendersPillWhenMismatchIsDetectedAfterRender()
    {
        using var context = CreateContext(out var monitor);

        var cut = context.Render<BrowserApplicationUpdateAlert>();
        await Assert.That(cut.Markup.Trim()).IsEmpty();

        monitor.ReportServerVersion("1.1.0");

        cut.WaitForAssertion(() => cut.Find("button.arbiter-update-pill"));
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
    public async Task ClassAttributeIsAddedToDefaultClass()
    {
        using var context = CreateContext(out var monitor);
        monitor.ReportServerVersion("1.1.0");

        var cut = context.Render<BrowserApplicationUpdateAlert>(p => p
            .Add(x => x.Message, "Update ready")
            .Add(x => x.Title, "Version 1.1.0 is ready")
            .AddUnmatched("class", "update-banner")
            .AddUnmatched("id", "update"));

        var pill = cut.Find("button");
        await Assert.That(pill.ClassName).IsEqualTo("arbiter-update-pill update-banner");
        await Assert.That(pill.Id).IsEqualTo("update");
        await Assert.That(pill.GetAttribute("title")).IsEqualTo("Version 1.1.0 is ready");
        await Assert.That(pill.TextContent).Contains("Update ready");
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
