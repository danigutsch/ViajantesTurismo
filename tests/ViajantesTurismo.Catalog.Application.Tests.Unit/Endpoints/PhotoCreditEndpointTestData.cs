using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Request bodies and addresses for the photo credit endpoint tests.</summary>
internal static class PhotoCreditEndpointTestData
{
    /// <summary>Creates a complete credit for a named photographer under a Creative Commons licence.</summary>
    public static CatalogPhotoCreditDto Credit(string creatorName = "Ana Silva") => new()
    {
        CreatorName = creatorName,
        CreatorKind = CatalogPhotoCreditCreatorKind.Person,
        WorkTitle = "Por do sol na Serra",
        SourceUrl = new Uri("https://archive.example.org/photos/serra"),
        License = CatalogPhotoCreditLicense.CcBy,
        LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/"),
    };

    /// <summary>Builds the address of an image's credit, or of one of its transitions.</summary>
    public static Uri Address(Guid imageId, string? transition = null) =>
        new($"/api/v1/catalog/media/images/{imageId:D}/credit{(transition is null ? string.Empty : "/" + transition)}", UriKind.Relative);
}
