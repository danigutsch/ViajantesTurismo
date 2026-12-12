namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>
/// Names the configuration section of the S3-compatible durable media object store, used for SeaweedFS and cloud
/// object storage alike.
/// </summary>
internal static class MediaObjectStorageConfiguration
{
    /// <summary>
    /// Gets the S3 configuration section name.
    /// </summary>
    public const string SectionName = "Catalog:MediaObjectStorage:S3";
}
