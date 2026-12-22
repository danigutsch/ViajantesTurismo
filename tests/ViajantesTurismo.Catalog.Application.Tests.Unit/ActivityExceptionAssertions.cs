using System.Diagnostics;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Assertions on the events that an activity recorded.</summary>
internal static class ActivityExceptionAssertions
{
    /// <summary>Requires that the activity recorded no <c>exception</c> event.</summary>
    /// <param name="activity">The stopped activity.</param>
    public static void ShouldNotHaveRecordedAnExceptionEvent(this Activity activity) =>
        activity.Events.ShouldNotContain(static activityEvent => string.Equals(activityEvent.Name, "exception", StringComparison.Ordinal));
}
