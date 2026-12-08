using System.Diagnostics;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Arbiter.OpenTelemetry.Server.Tests;

public sealed class HostApplicationBuilderExtensionsTests
{
    [Test]
    public async Task AddOpenTelemetryPromotesFailedActivitiesBeforeExport()
    {
        var sourceName = $"{nameof(HostApplicationBuilderExtensionsTests)}.{Guid.NewGuid():N}";
        var exported = new CapturingProcessor(sourceName);

        var builder = Host.CreateApplicationBuilder();
        builder.AddOpenTelemetry(
            configureTracing: tracing => tracing
                .AddSource(sourceName)
                .AddProcessor(exported));

        using var host = builder.Build();
        _ = host.Services.GetRequiredService<TracerProvider>();

        using var source = new ActivitySource(sourceName);

        using (var failed = source.StartActivity("failed", ActivityKind.Internal, parentContext: default)!)
            failed.SetStatus(ActivityStatusCode.Error);

        using (source.StartActivity("succeeded", ActivityKind.Internal, parentContext: default)!)
        {
        }

        exported.Recorded.Should().BeEquivalentTo(
            new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                ["failed"] = true,
                ["succeeded"] = false,
            });
    }

    [Test]
    public async Task AddOpenTelemetryListensToAllArbiterSources()
    {
        var sourceName = $"Arbiter.{nameof(HostApplicationBuilderExtensionsTests)}.{Guid.NewGuid():N}";
        var exported = new CapturingProcessor(sourceName);

        var builder = Host.CreateApplicationBuilder();
        builder.AddOpenTelemetry(configureTracing: tracing => tracing.AddProcessor(exported));

        using var host = builder.Build();
        _ = host.Services.GetRequiredService<TracerProvider>();

        using var source = new ActivitySource(sourceName);

        using (source.StartActivity("arbiter", ActivityKind.Internal, parentContext: default))
        {
        }

        exported.Recorded.Should().ContainKey("arbiter");
    }

    // only records activities from its own source, as tests run in parallel and every provider listens to Arbiter.*
    private sealed class CapturingProcessor(string sourceName) : BaseProcessor<Activity>
    {
        public Dictionary<string, bool> Recorded { get; } = new(StringComparer.Ordinal);

        // every processor starts before any ends, so clearing the flag here simulates a sampler's RecordOnly decision,
        // which can't be set with a sampler as another listener, such as the test framework's, can sample it as recorded
        public override void OnStart(Activity data)
        {
            if (IsOwnSource(data))
                data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
        }

        public override void OnEnd(Activity data)
        {
            if (IsOwnSource(data))
                Recorded[data.DisplayName] = data.Recorded;
        }

        private bool IsOwnSource(Activity data)
            => string.Equals(data.Source.Name, sourceName, StringComparison.Ordinal);
    }
}
