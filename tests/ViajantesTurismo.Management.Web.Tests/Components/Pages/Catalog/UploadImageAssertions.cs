using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on the image upload page.</summary>
internal static class UploadImageAssertions
{
    /// <summary>Asserts the tour image is reported as canceled and no error replaced that status.</summary>
    public static void ShouldShowOnlyTheCanceledStatus(this IRenderedComponent<UploadImage> page)
    {
        page.Find("[data-upload-status]").TextContent.ShouldBe("Canceled: tour-image.jpg. Retry when ready.");
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }
}
