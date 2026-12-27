---
name: arbiter-opentelemetry
description: Use when wiring OpenTelemetry tracing/metrics for Arbiter — adding the mediator ActivitySource and Meter (MediatorTelemetry.SourceName / MediatorTelemetry.MeterName), calling Arbiter.OpenTelemetry.Server.AddOpenTelemetry on a HostApplicationBuilder, always exporting failed or force-recorded activities with FailedActivityProcessor / ForceRecord, or exposing log queries via Arbiter.OpenTelemetry.Monitor.AddLogQuery.
---

# Arbiter OpenTelemetry

Three packages, layered:

| Package | Purpose |
| --- | --- |
| `Arbiter.OpenTelemetry`        | Shared models + the `MediatorTelemetry` ActivitySource/Meter names |
| `Arbiter.OpenTelemetry.Server` | One-call `AddOpenTelemetry` extension for ASP.NET Core hosts, pre-wires mediator and messaging sources |
| `Arbiter.OpenTelemetry.Monitor`| `AddLogQuery` — exposes telemetry log queries via the CQRS pipeline |

## Manual wiring (any host)

```bash
dotnet add package Arbiter.Mediation
dotnet add package OpenTelemetry.Extensions.Hosting
```

```csharp
using Arbiter.Mediation;
using Arbiter.Messaging.ServiceBus;
using Arbiter.Messaging.WebPubSub;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddSource(
            MediatorTelemetry.SourceName,
            ServiceBusTelemetry.SourceName,
            WebPubSubTelemetry.SourceName)
        .AddAspNetCoreInstrumentation()
        .AddOtlpExporter())
    .WithMetrics(m => m
        .AddMeter(MediatorTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
        .AddOtlpExporter());
```

Register the source constants for the Arbiter packages used by the application. Messaging packages use BCL
`ActivitySource` instrumentation and do not require an OpenTelemetry SDK dependency.

## One-call wiring (ASP.NET Core)

```bash
dotnet add package Arbiter.OpenTelemetry.Server
```

```csharp
using Arbiter.OpenTelemetry.Server;

var builder = WebApplication.CreateBuilder(args);

builder.AddOpenTelemetry(
    configureOptions:   opts    => opts.ServiceName = "MyService",
    configureMetrics:   metrics => metrics.AddRuntimeInstrumentation(),
    configureTracing:   tracing => tracing.AddHttpClientInstrumentation(),
    configureOpenTelemetry: ot  => ot.UseAzureMonitor() // optional
);
```

The extension auto-adds the mediator source/meter, Service Bus and Web PubSub sources, ASP.NET Core instrumentation,
`FailedActivityProcessor`, and an exporter when `OTEL_EXPORTER_OTLP_ENDPOINT` is configured.

## Always export failed activities

With a sampler that records the activities it does not sample, such as the Azure Monitor sampler,
`FailedActivityProcessor` exports failed activities even when they were not sampled. An activity is failed when its
status is `Error`, or it is a server activity with an HTTP status code of 400 or greater, other than 404.
`AddOpenTelemetry` registers it before any exporter, so no extra configuration is needed. With manual wiring, add it
before the exporter:

```csharp
using Arbiter.OpenTelemetry.Server;

services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddProcessor<FailedActivityProcessor>()
        .AddOtlpExporter());
```

Force an activity to be exported for a condition that is not a failure with `ForceRecord`, which sets the
`force_record` tag. Call it before the activity ends; only that activity is promoted, not its parent or children.

```csharp
if (needsInvestigation)
    Activity.Current.ForceRecord();
```

## Log query API

```bash
dotnet add package Arbiter.OpenTelemetry.Monitor
```

```csharp
using Arbiter.OpenTelemetry.Monitor;

services.AddCommandQuery();
services.AddLogQuery();      // registers handlers for the log-query requests
```

Then send the log queries through `IMediator` / `IDispatcher` just like any other Arbiter query — useful for surfacing observability data inside an admin UI.

## Notes

- Don't add `MediatorTelemetry.SourceName` twice — the server extension already wires it.
- Don't add `FailedActivityProcessor` in `configureTracing` — the server extension already wires it.
- If you only need metrics or only traces, pass `null` to the unused configurator delegate.

## Reference

- Source: https://github.com/loresoft/Arbiter/tree/main/src/Arbiter.OpenTelemetry
- Server extension: https://github.com/loresoft/Arbiter/blob/main/src/Arbiter.OpenTelemetry.Server/HostApplicationBuilderExtensions.cs
