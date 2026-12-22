using ImageMagick;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Builds photo bytes that the upload tests send.</summary>
internal static class UploadTestPhoto
{
    /// <summary>Creates a blue JPEG photo of 320 by 160 pixels.</summary>
    public static byte[] BlueJpeg()
    {
        using var image = new MagickImage(MagickColors.Blue, 320, 160);
        return image.ToByteArray(MagickFormat.Jpeg);
    }
}
