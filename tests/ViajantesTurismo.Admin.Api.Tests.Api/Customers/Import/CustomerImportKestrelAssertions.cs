using SharedKernel.Testing.Metrics;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Customers.Import;

/// <summary>Asserts what a customer import left behind on the server.</summary>
internal static class CustomerImportKestrelAssertions
{
    /// <summary>Asserts the scanner never ran and no customer was stored.</summary>
    public static void ShouldHaveScannedAndStoredNothing(this CustomerImportKestrelScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        scenario.ScanProbe.Recorder.CallCount.ShouldBe(0);
        scenario.Store.AllCustomers.ShouldBeEmpty();
    }

    /// <summary>Asserts that exactly one import attempt was counted, under <paramref name="outcome" />.</summary>
    public static void ShouldHaveRecordedOneImportAttempt(this MeterCollector metrics, string outcome)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        var (_, _, tags) = metrics.MeasurementsOf("admin.customer_import.attempts").ShouldHaveSingleItem();
        tags.ShouldContain(new KeyValuePair<string, object?>("import.outcome", outcome));
    }
}
