using System.Diagnostics;

namespace Arbiter.OpenTelemetry.Server.Tests;

public sealed class FailedActivityProcessorTests : IDisposable
{
    private readonly ActivitySource _source = new($"{nameof(FailedActivityProcessorTests)}.{Guid.NewGuid():N}");
    private readonly ActivityListener _listener;

    public FailedActivityProcessorTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source == _source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private Activity StartUnsampledActivity(ActivityKind kind)
    {
        var activity = _source.StartActivity("test", kind, parentContext: default)!;

        // record all data without the Recorded flag, the same as a sampler's RecordOnly decision; set explicitly as
        // another listener, such as the test framework's, can sample the activity as recorded
        activity.IsAllDataRequested = true;
        activity.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;

        return activity;
    }

    [Test]
    [Arguments(ActivityKind.Server, 500, ActivityStatusCode.Unset, true)]
    [Arguments(ActivityKind.Server, 400, ActivityStatusCode.Unset, true)]
    [Arguments(ActivityKind.Server, 404, ActivityStatusCode.Unset, false)]
    [Arguments(ActivityKind.Server, 200, ActivityStatusCode.Unset, false)]
    [Arguments(ActivityKind.Client, 404, ActivityStatusCode.Unset, false)]
    [Arguments(ActivityKind.Client, null, ActivityStatusCode.Error, true)]
    [Arguments(ActivityKind.Internal, null, ActivityStatusCode.Ok, false)]
    public async Task OnEndPromotesOnlyFailedActivities(ActivityKind kind, int? statusCode, ActivityStatusCode status, bool expectedRecorded)
    {
        using var activity = StartUnsampledActivity(kind);
        activity.Recorded.Should().BeFalse();

        if (statusCode.HasValue)
            activity.SetTag("http.response.status_code", statusCode.Value);

        activity.SetStatus(status);
        activity.Stop();

        using var processor = new FailedActivityProcessor();
        processor.OnEnd(activity);

        activity.Recorded.Should().Be(expectedRecorded);
    }

    [Test]
    public async Task OnEndPromotesLongStatusCode()
    {
        using var activity = StartUnsampledActivity(ActivityKind.Server);
        activity.SetTag("http.response.status_code", 500L);
        activity.Stop();

        using var processor = new FailedActivityProcessor();
        processor.OnEnd(activity);

        activity.Recorded.Should().BeTrue();
    }

    [Test]
    [Arguments(true, true)]
    [Arguments(false, false)]
    [Arguments("true", false)]
    public async Task OnEndPromotesForceRecordedActivities(object tagValue, bool expectedRecorded)
    {
        using var activity = StartUnsampledActivity(ActivityKind.Internal);
        activity.SetTag(FailedActivityProcessor.ForceRecordTag, tagValue);
        activity.Stop();

        using var processor = new FailedActivityProcessor();
        processor.OnEnd(activity);

        activity.Recorded.Should().Be(expectedRecorded);
    }

    [Test]
    public async Task OnEndSkipsActivitiesNotRecordingData()
    {
        using var activity = StartUnsampledActivity(ActivityKind.Server);
        activity.SetStatus(ActivityStatusCode.Error);
        activity.Stop();
        activity.IsAllDataRequested = false;

        using var processor = new FailedActivityProcessor();
        processor.OnEnd(activity);

        activity.Recorded.Should().BeFalse();
    }

    [Test]
    public async Task ForceRecordPromotesActivity()
    {
        using var activity = StartUnsampledActivity(ActivityKind.Internal);
        activity.ForceRecord().Should().BeSameAs(activity);
        activity.Stop();

        using var processor = new FailedActivityProcessor();
        processor.OnEnd(activity);

        activity.Recorded.Should().BeTrue();
    }

    [Test]
    public async Task ForceRecordWithNullActivityReturnsNull()
    {
        Activity? activity = null;

        activity.ForceRecord().Should().BeNull();
    }

    public void Dispose()
    {
        _listener.Dispose();
        _source.Dispose();
    }
}
