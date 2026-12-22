using System.Diagnostics;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Expectations on the activity of an admin contract client call.</summary>
internal static class ClientActivityShouldExtensions
{
    private const string StatusCodeTag = "http.response.status_code";

    /// <summary>Expects a client activity of the admin API that carries the operation, the status and the outcome.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="operation">The operation the call was for.</param>
    /// <param name="statusCode">The HTTP status the call received.</param>
    /// <param name="outcome">The outcome kind of the call.</param>
    public static void ShouldBeClientCall(this Activity activity, string operation, int statusCode, string outcome)
    {
        activity.Kind.ShouldBe(ActivityKind.Client);
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.api_area", "admin"));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.operation", operation));
        activity.TagObjects.ShouldContain(new KeyValuePair<string, object?>(StatusCodeTag, statusCode));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", outcome));
    }

    /// <summary>Expects an activity of a call that never received a status.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="outcome">The outcome kind of the call.</param>
    public static void ShouldReportOutcomeWithoutStatus(this Activity activity, string outcome)
    {
        activity.TagObjects.Any(tag => tag.Key == StatusCodeTag).ShouldBeFalse();
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", outcome));
    }

    /// <summary>Expects that no tag, baggage item or event tag of the activity holds the value.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="value">The value that must not be exposed.</param>
    public static void ShouldNotExpose(this Activity activity, string value)
    {
        activity.Tags.Any(tag => tag.Value?.Contains(value, StringComparison.Ordinal) == true).ShouldBeFalse();
        activity.Baggage.Any(item => item.Value?.Contains(value, StringComparison.Ordinal) == true).ShouldBeFalse();
        activity.Events
            .SelectMany(@event => @event.Tags)
            .Any(tag => tag.Value?.ToString()?.Contains(value, StringComparison.Ordinal) == true)
            .ShouldBeFalse();
    }
}
