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
}
