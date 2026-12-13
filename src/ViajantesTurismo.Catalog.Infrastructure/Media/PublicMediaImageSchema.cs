namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Database object names for public media image tables.</summary>
internal static class PublicMediaImageSchema
{
    /// <summary>Name of the private upload fingerprint property.</summary>
    internal const string UploadFingerprint = "UploadFingerprint";

    /// <summary>The unique rule of the image key, reported when an upload is repeated with its own identifier.</summary>
    internal const string IdRule = "catalog.media-image-id";

    /// <summary>The unique rule of the fingerprint, reported when the same upload was stored at the same time.</summary>
    internal const string UploadFingerprintRule = "catalog.upload-fingerprint";
}
