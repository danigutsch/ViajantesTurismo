using System.Diagnostics;
using SharedKernel.Testing.Metrics;
using ViajantesTurismo.Admin.Api.Customers.Import;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Customers.Import;

/// <summary>Covers the bounded size dimension of customer import measurements.</summary>
public sealed class CustomerImportTelemetrySizeBucketTests
{
    [Theory]
    [InlineData(0, "unknown")]
    [InlineData(1, "up_to_64_kib")]
    [InlineData(64 * 1024, "up_to_64_kib")]
    [InlineData((64 * 1024) + 1, "up_to_256_kib")]
    [InlineData((256 * 1024) + 1, "up_to_1_mib")]
    [InlineData(1024 * 1024, "up_to_1_mib")]
    [InlineData((1024 * 1024) + 1, "over_limit")]
    [InlineData(long.MaxValue, "over_limit")]
    public void An_attempt_is_counted_in_the_bucket_of_its_declared_length(long length, string expectedBucket)
    {
        // Arrange
        using var meters = new MeterCollector();
        using var recorder = MeterCollector.Attach(meters);
        var telemetry = new CustomerImportTelemetry(meters);

        // Act
        telemetry.Record(CustomerImportTelemetry.Operation.Import, CustomerImportTelemetry.Outcome.Rejected, length, Stopwatch.GetTimestamp());

        // Assert
        var (_, value, tags) = recorder.MeasurementsOf("admin.customer_import.attempts").ShouldHaveSingleItem();
        value.ShouldBe(1);
        tags.ShouldContain(new KeyValuePair<string, object?>("import.size_bucket", expectedBucket));
        tags.ShouldContain(new KeyValuePair<string, object?>("import.outcome", "rejected"));
        recorder.MeasurementsOf("admin.customer_import.duration").ShouldHaveSingleItem();
    }
}
