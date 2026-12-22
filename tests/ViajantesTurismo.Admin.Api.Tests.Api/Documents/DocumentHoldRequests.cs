using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Builds the JSON bodies of the hold endpoints.</summary>
internal static class DocumentHoldRequests
{
    /// <summary>The body of a valid hold placement.</summary>
    internal const string ValidPlacement = """{"id":"01980000-0000-7000-8000-000000000003","basis":"LegalClaim","purposeCode":"purpose.claim-001","authorityReference":"authority:case-0001","reviewDueAt":"2999-01-01T00:00:00Z"}""";

    /// <summary>Creates the content of a request that carries the given JSON text.</summary>
    internal static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    /// <summary>Creates the content of a valid hold placement.</summary>
    internal static StringContent ValidPlacementContent() => Json(ValidPlacement);

    /// <summary>Creates the content of a hold placement with the given basis, purpose code and authority reference texts.</summary>
    internal static StringContent Placement(string basis, string purposeCode, string authorityReference) =>
        Json($$"""{"id":"01980000-0000-7000-8000-000000000003","basis":"{{basis}}","purposeCode":"{{purposeCode}}","authorityReference":"{{authorityReference}}","reviewDueAt":"2999-01-01T00:00:00Z"}""");

    /// <summary>Creates the content of a release request with a new identifier and the given reason code.</summary>
    internal static StringContent Release(string reasonCode = "reason.case-closed") =>
        Json($$"""{"id":"{{Guid.CreateVersion7()}}","reasonCode":"{{reasonCode}}"}""");
}
