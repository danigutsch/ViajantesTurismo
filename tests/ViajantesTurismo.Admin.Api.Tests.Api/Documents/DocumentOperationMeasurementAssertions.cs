using SharedKernel.Testing.Metrics;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Names what a test expects of the document operation measurements of a host.</summary>
internal static class DocumentOperationMeasurementAssertions
{
    /// <summary>Asserts that exactly one document operation was measured once, with the operation and outcome tags.</summary>
    public static void ShouldHaveMeasuredOnce(this MeterCollector metrics, string operation, string outcome)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        var (_, count, tags) = metrics.MeasurementsOf("admin.document.operation").ShouldHaveSingleItem();
        count.ShouldBe(1L);
        tags.ToArray().ShouldBe(
        [
            new KeyValuePair<string, object?>("document.operation", operation),
            new KeyValuePair<string, object?>("document.outcome", outcome),
        ]);
    }
}
