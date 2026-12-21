using SharedKernel.Testing;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Assertions about what an image upload reports and sends.</summary>
internal static class ImageUploadShouldExtensions
{
    /// <summary>Verifies that the upload fails with the read failure of the content and disposes the content.</summary>
    public static async Task ShouldPreserveReadFailure(this Func<Task> upload, ThrowingReadStream content)
    {
        var exception = await upload.ShouldThrow<IOException>();
        exception.Message.ShouldBe(CatalogTourImageUploads.ReadFailureMessage);
        content.IsDisposed.ShouldBeTrue();
    }

    /// <summary>Verifies that the request body carries the seekable file as <c>mountain.jpg</c>.</summary>
    public static void ShouldCarryTheMountainFile(this string requestBody)
    {
        requestBody.ShouldContain(CatalogTourImageUploads.SeekableContentText, StringComparison.Ordinal);
        requestBody.ShouldContain("filename=mountain.jpg", StringComparison.Ordinal);
    }
}
