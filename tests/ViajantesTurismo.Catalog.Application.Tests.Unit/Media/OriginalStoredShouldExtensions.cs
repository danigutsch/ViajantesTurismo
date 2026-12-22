namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Assertions on what an <see cref="OriginalStoredScenario"/> kept in its object store.</summary>
internal static class OriginalStoredShouldExtensions
{
    /// <summary>Asserts that the object store holds the named variant of the image for the processing version.</summary>
    internal static void ShouldHaveStoredVariant(this OriginalStoredScenario scenario, int version, string variant)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        scenario.ObjectStore.ObjectKeys.ShouldContain($"media/{scenario.MediaImageId:N}/v{version}/{variant}");
    }
}
