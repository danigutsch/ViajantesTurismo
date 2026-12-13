using System.Security.Cryptography;
using System.Text;
using SharedKernel.DocumentRendering;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Builds the branding data that decorates one immutable document revision.
/// </summary>
internal static class DocumentBrandingSnapshotFactory
{
    /// <summary>Builds the snapshot from the current branding projection, hashing its appearance into a version.</summary>
    public static CapturedBranding FromProjection(BrandingProjectionState projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        var logoUri = ToDataUri(projection.Logo);
        var footerText = projection.BrandName;
        var source = string.Join("\n", projection.BrandName, logoUri is null ? string.Empty : projection.Logo!.Sha256, projection.PrimaryColor,
            projection.AccentColor, projection.BackgroundColor, projection.TextColor, projection.HeadingFontFamily, projection.BodyFontFamily, footerText);
        var version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        return new CapturedBranding(
            new DocumentBrandingSnapshot(
                version,
                projection.BrandName,
                logoUri,
                projection.PrimaryColor,
                projection.AccentColor,
                projection.BackgroundColor,
                projection.TextColor,
                projection.HeadingFontFamily,
                projection.BodyFontFamily,
                footerText),
            projection.SourceRevision);
    }

    private static Uri? ToDataUri(BrandingProjectionLogo? logo)
    {
        if (logo is null)
        {
            return null;
        }

        var dataUri = $"data:{logo.ContentType};base64,{Convert.ToBase64String(logo.Content.Span)}";
        return WebAssetUriSanitizer.NormalizeRasterDataImage(dataUri, DocumentLimits.MaxBrandingLogoUriLength) is { } valid
            ? new Uri(valid, UriKind.Absolute)
            : null;
    }
}
