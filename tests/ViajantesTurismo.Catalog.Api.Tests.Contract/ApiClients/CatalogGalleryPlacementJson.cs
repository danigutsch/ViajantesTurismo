namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the JSON that the Catalog API sends for a gallery placement.</summary>
internal static class CatalogGalleryPlacementJson
{
    /// <summary>A placement of the tour with the sequence, intent and status code.</summary>
    public static string Placement(
        string tour, long sequence, string intent, int status = 0, string acceptedAt = "2026-11-28T10:00:00Z") =>
        FormattableString.Invariant($$"""
            {"catalogTourId":"{{tour}}","sequence":{{sequence}},"intentId":"{{intent}}","status":{{status}},
             "revision":null,"acceptedAt":"{{acceptedAt}}","terminalAt":null}
            """);
}
