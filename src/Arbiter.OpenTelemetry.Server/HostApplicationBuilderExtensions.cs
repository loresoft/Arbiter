using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Arbiter.OpenTelemetry.Server;

/// <summary>
/// Extension methods for configuring OpenTelemetry in a host application builder.
/// </summary>
public static class HostApplicationBuilderExtensions
{
    // matches every Arbiter activity source and meter, such as Arbiter.Mediation, Arbiter.Dispatcher and Arbiter.Messaging.*,
    // so instrumentation added by new packages is collected without updating this list
    private const string ArbiterInstrumentationName = "Arbiter.*";

    /// <summary>
    /// Adds and configures OpenTelemetry services including logging, metrics, and tracing.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configureOptions">Optional action to configure logging, build version, and ASP.NET Core tracing filters.</param>
    /// <param name="configureMetrics">Optional action to customize the metrics provider configuration.</param>
    /// <param name="configureTracing">Optional action to customize the tracing provider configuration.</param>
    /// <param name="configureOpenTelemetry">Optional action to customize the overall OpenTelemetry configuration.</param>
    /// <returns>The host application builder for method chaining.</returns>
    /// <remarks>
    /// This extension method configures:
    /// <list type="bullet">
    /// <item>Logging with appropriate log levels and activity tracking options</item>
    /// <item>Log enrichment with stack traces and exception messages</item>
    /// <item>OpenTelemetry logging with formatted messages and scopes</item>
    /// <item>Application metadata (name, optional version, environment)</item>
    /// <item>Resource attributes for service identification</item>
    /// <item>Metrics for ASP.NET Core, HTTP, runtime, SQL Client, and all <c>Arbiter.*</c> meters</item>
    /// <item>Tracing for ASP.NET Core, HTTP, SQL Client, and all <c>Arbiter.*</c> activity sources, with optional request path filtering</item>
    /// <item><see cref="FailedActivityProcessor" /> to export failed and force-recorded activities the sampler did not sample</item>
    /// <item>OTLP exporter if OTEL_EXPORTER_OTLP_ENDPOINT is configured</item>
    /// </list>
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "MA0051:Method is too long", Justification = "Configuration method is inherently long due to multiple setup steps")]
    public static IHostApplicationBuilder AddOpenTelemetry(
        this IHostApplicationBuilder builder,
        Action<OpenTelemetryServerOptions>? configureOptions = null,
        Action<MeterProviderBuilder>? configureMetrics = null,
        Action<TracerProviderBuilder>? configureTracing = null,
        Action<OpenTelemetryBuilder>? configureOpenTelemetry = null)
    {
        var serverOptions = new OpenTelemetryServerOptions();
        configureOptions?.Invoke(serverOptions);

        // read once, as the tracing filter runs for every request; a segment without a leading slash gets one, as it
        // would otherwise throw in the filter, which leaves every request untraced
        string[] filteredSegments =
        [
            .. serverOptions.FilteredSegments
                .Where(segment => !string.IsNullOrWhiteSpace(segment))
                .Select(segment => segment.StartsWith('/') ? segment : "/" + segment),
        ];

        ConfigureLogging(builder.Logging, serverOptions);

        // add application metadata to both logs and telemetry, such as application name, build version, and environment name
        builder.Services
            .AddApplicationMetadata(metadataOptions =>
            {
                metadataOptions.ApplicationName = builder.Environment.ApplicationName;
                metadataOptions.BuildVersion = serverOptions.BuildVersion;
                metadataOptions.EnvironmentName = builder.Environment.EnvironmentName;
            })
            .AddApplicationLogEnricher(options =>
            {
                options.ApplicationName = true;
                options.BuildVersion = true;
                options.EnvironmentName = true;
            });

        var openTelemetryBuilder = builder.Services
            .AddOpenTelemetry();

        // configure resource attributes to include service name and version,
        // which will be used for both metrics and traces
        openTelemetryBuilder
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: builder.Environment.ApplicationName,
                    serviceVersion: serverOptions.BuildVersion
                )
                .AddEnvironmentVariableDetector()
            );

        openTelemetryBuilder
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddSqlClientInstrumentation()
                    .AddMeter(ArbiterInstrumentationName);

                // allow for additional custom configuration of metrics
                configureMetrics?.Invoke(metrics);
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = context => ShouldTraceRequest(context, filteredSegments))
                    .AddHttpClientInstrumentation()
                    .AddSqlClientInstrumentation()
                    .AddSource(ArbiterInstrumentationName);

                // added before custom configuration and exporters, as it must run before the exporter
                tracing.AddProcessor<FailedActivityProcessor>();

                // allow for additional custom configuration of tracing
                configureTracing?.Invoke(tracing);
            });

        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        if (useOtlpExporter)
            openTelemetryBuilder.UseOtlpExporter();

        // allow for additional custom configuration of OpenTelemetry
        configureOpenTelemetry?.Invoke(openTelemetryBuilder);

        return builder;
    }

    private static bool ShouldTraceRequest(HttpContext context, string[] filteredSegments)
    {
        // a loop over an array doesn't allocate, where a lambda capturing the context would on every request
        if (filteredSegments.Length == 0)
            return true;

        var path = context.Request.Path;
        foreach (var segment in filteredSegments)
        {
            if (path.StartsWithSegments(segment, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static void ConfigureLogging(ILoggingBuilder logging, OpenTelemetryServerOptions options)
    {
        logging.SetMinimumLevel(options.MinimumLogLevel);

        foreach (var filter in options.LoggingFilters)
            logging.AddFilter(filter.Key, filter.Value);

        // configure activity tracking options to include trace and span identifiers, as well as tags and other relevant information
        logging
            .Configure(options =>
            {
                options.ActivityTrackingOptions =
                    ActivityTrackingOptions.TraceId |
                    ActivityTrackingOptions.SpanId |
                    ActivityTrackingOptions.ParentId |
                    ActivityTrackingOptions.TraceFlags |
                    ActivityTrackingOptions.TraceState |
                    ActivityTrackingOptions.Tags;
            });

        // enrich logs with additional context, such as stack traces and exception messages
        logging
            .EnableEnrichment(options =>
            {
                options.CaptureStackTraces = true;
                options.UseFileInfoForStackTraces = true;
                options.IncludeExceptionMessage = true;
            });

        // configure OpenTelemetry logging to include formatted messages, scopes, and state values
        logging
            .AddOpenTelemetry(options =>
            {
                options.IncludeFormattedMessage = true;
                options.IncludeScopes = true;
                options.ParseStateValues = true;
            });
    }
}
