using SharedKernel.Testing.Metrics;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Assertions on the telemetry of a draft purge.</summary>
internal static class DocumentDraftPurgeAssertions
{
    /// <summary>Asserts that exactly one draft purge operation was counted, with the given outcome.</summary>
    /// <param name="metrics">The collected measurements.</param>
    /// <param name="outcome">The expected outcome tag.</param>
    public static void ShouldHaveCountedOnePurge(this MeterCollector metrics, string outcome)
    {
        var (_, count, tags) = metrics.Measurements.ShouldHaveSingleItem();
        count.ShouldBe(1d);
        tags.ToArray().ShouldBe(
        [
            new KeyValuePair<string, object?>("document.operation", "purge_drafts"),
            new KeyValuePair<string, object?>("document.outcome", outcome),
        ]);
    }
}
