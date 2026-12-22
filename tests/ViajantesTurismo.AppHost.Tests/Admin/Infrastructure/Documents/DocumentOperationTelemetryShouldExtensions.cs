using SharedKernel.Testing.Metrics;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Assertions on the counter increments a document operation telemetry recorded.</summary>
internal static class DocumentOperationTelemetryShouldExtensions
{
    /// <summary>Asserts that exactly one increment of one was recorded, tagged with the operation and outcome names.</summary>
    public static void ShouldHaveCountedOnce(this MeterCollector metrics, string operation, string outcome)
    {
        var (_, count, tags) = metrics.Measurements.ShouldHaveSingleItem();
        count.ShouldBe(1);
        (
            tags.Single(tag => tag.Key == "document.operation").Value as string,
            tags.Single(tag => tag.Key == "document.outcome").Value as string)
            .ShouldBe((operation, outcome));
    }
}
