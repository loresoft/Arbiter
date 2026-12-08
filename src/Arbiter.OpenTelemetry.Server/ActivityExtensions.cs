using System.Diagnostics;

namespace Arbiter.OpenTelemetry.Server;

/// <summary>
/// Extension methods for <see cref="Activity" />.
/// </summary>
public static class ActivityExtensions
{
    /// <summary>
    /// Forces the activity to be exported even when the sampler did not sample it.
    /// </summary>
    /// <param name="activity">The activity to force record, typically <see cref="Activity.Current" />.</param>
    /// <returns>The <paramref name="activity" /> for chaining, or <see langword="null" /> when it is <see langword="null" />.</returns>
    /// <remarks>
    /// Requires <see cref="FailedActivityProcessor" /> to be registered, and must be called before the activity ends.
    /// Only this activity is promoted, not its parent or child activities.
    /// </remarks>
    public static Activity? ForceRecord(this Activity? activity)
        => activity?.SetTag(FailedActivityProcessor.ForceRecordTag, value: true);
}
