namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about what a tour image upload left behind.</summary>
internal static class MediaUploadKestrelScenarioShouldExtensions
{
    /// <summary>Verifies that no image was scanned or persisted.</summary>
    public static async Task ShouldHaveScannedAndPersistedNothing(this MediaUploadKestrelScenario scenario, CancellationToken ct)
    {
        scenario.Scans.Scans.ShouldBeEmpty();
        var persistedImages = await scenario.PersistedImageCount(ct);
        persistedImages.ShouldBe(0);
    }

    /// <summary>Verifies that no image was scanned, persisted or written to the object store.</summary>
    public static async Task ShouldHaveScannedPersistedAndStoredNothing(this MediaUploadKestrelScenario scenario, CancellationToken ct)
    {
        await scenario.ShouldHaveScannedAndPersistedNothing(ct);
        var storedObjects = await scenario.StoredObjectCount(ct);
        storedObjects.ShouldBe(0);
    }
}
