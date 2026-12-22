namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the JSON that the Catalog API sends for a photo credit review.</summary>
internal static class CatalogPhotoCreditJson
{
    /// <summary>The review of the image's credit by Ana Souza, in the status.</summary>
    public static string Review(string image, string status) =>
        $$"""
            {"imageId":"{{image}}","status":"{{status}}",
             "credit":{"creatorName":"Ana Souza","creatorKind":"Person","license":"CcBy"},"audit":[]}
            """;
}
