namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Assertions on what the exact upload scanner received.</summary>
internal static class ExactGalleryUploadScannerShouldExtensions
{
    /// <summary>Asserts that every scan began at the start of the stream, with the announced length and the original bytes.</summary>
    public static void ShouldHaveReceivedTheOriginal(this ExactGalleryUploadScanner scanner)
    {
        foreach (var upload in scanner.Uploads)
        {
            upload.Position.ShouldBe(0);
            upload.Length.ShouldBe(scanner.ExpectedLength);
            upload.HasExpectedBytes.ShouldBeTrue();
        }
    }
}
