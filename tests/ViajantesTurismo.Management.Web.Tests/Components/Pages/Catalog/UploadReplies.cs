namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Replies of the image upload API.</summary>
internal static class UploadReplies
{
    /// <summary>An accepted image described as <paramref name="altText" />.</summary>
    public static CatalogMediaImageDto Accepted(string altText) => new()
    {
        Id = Guid.CreateVersion7(),
        AltText = altText,
        ResponsiveVariants = []
    };
}
