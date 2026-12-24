namespace ViajantesTurismo.Public.Web.Privacy;

/// <summary>The third-party browser tags that configuration turned on; a blank id leaves its tag off.</summary>
/// <param name="GoogleMeasurementId">The Google tag measurement id, or blank.</param>
/// <param name="MetaPixelId">The Meta Pixel id, or blank.</param>
internal sealed record PublicWebTags(string? GoogleMeasurementId, string? MetaPixelId)
{
    /// <summary>Gets whether the Google tag is on.</summary>
    public bool Google => !string.IsNullOrWhiteSpace(GoogleMeasurementId);

    /// <summary>Gets whether the Meta Pixel is on.</summary>
    public bool Meta => !string.IsNullOrWhiteSpace(MetaPixelId);

    /// <summary>Gets whether any tag is on, which is when pages carry inline scripts.</summary>
    public bool Any => Google || Meta;
}
