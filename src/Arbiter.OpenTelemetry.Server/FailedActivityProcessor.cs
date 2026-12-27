using System.Diagnostics;

using OpenTelemetry;

namespace Arbiter.OpenTelemetry.Server;

/// <summary>
/// Promotes failed or force-recorded activities the sampler did not sample so they are always exported.
/// </summary>
/// <remarks>
/// <para>
/// An activity is failed when its status is <see cref="ActivityStatusCode.Error" />, or it is a server activity that
/// responded with an HTTP status code of 400 or greater, other than 404 Not Found. An activity is force-recorded when
/// its <see cref="ForceRecordTag" /> tag is <see langword="true" />, see
/// <see cref="ActivityExtensions.ForceRecord(Activity?)" />.
/// </para>
/// <para>
/// Requires a sampler that records the activities it does not sample, as the Azure Monitor sampler does, and must be
/// added before the exporter so it runs first. Only the activity itself is promoted, not its parent or child
/// activities.
/// </para>
/// <para>
/// Registered by <see cref="HostApplicationBuilderExtensions.AddOpenTelemetry" />; otherwise, add it with
/// <c>tracing.AddProcessor&lt;FailedActivityProcessor&gt;()</c> before the exporter.
/// </para>
/// </remarks>
public sealed class FailedActivityProcessor : BaseProcessor<Activity>
{
    /// <summary>
    /// The tag that, when set to <see langword="true" />, forces the activity to be exported.
    /// </summary>
    public const string ForceRecordTag = "force_record";

    private const string StatusCodeTag = "http.response.status_code";

    /// <inheritdoc />
    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Recorded || !data.IsAllDataRequested)
            return;

        if (IsForceRecorded(data) || IsFailed(data))
            data.ActivityTraceFlags |= ActivityTraceFlags.Recorded;
    }

    private static bool IsForceRecorded(Activity activity)
        => activity.GetTagItem(ForceRecordTag) is true;

    private static bool IsFailed(Activity activity)
    {
        if (activity.Status == ActivityStatusCode.Error)
            return true;

        if (activity.Kind != ActivityKind.Server)
            return false;

        return activity.GetTagItem(StatusCodeTag) switch
        {
            int statusCode => IsFailedStatusCode(statusCode),
            long statusCode => IsFailedStatusCode(statusCode),
            _ => false,
        };
    }

    private static bool IsFailedStatusCode(long statusCode)
        => statusCode >= 400 && statusCode != 404;
}
