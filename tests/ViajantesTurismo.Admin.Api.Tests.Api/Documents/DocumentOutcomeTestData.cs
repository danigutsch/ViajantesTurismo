using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Builds the document read model used by the document outcome tests.</summary>
internal static class DocumentOutcomeTestData
{
    /// <summary>Creates the read model of an approved booking contract revision.</summary>
    public static GetDocumentDto Document(Guid id, int revision) => new()
    {
        Id = id,
        BookingId = Guid.CreateVersion7(),
        Revision = revision,
        TemplateId = "tour-service-contract",
        TemplateVersion = "1",
        SourceVersion = "SOURCE-VERSION",
        Status = DocumentStatusDto.Approved,
        Fields = [],
        CreatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
        UpdatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc),
        HasFinalizedArtifact = false,
        RequiresRegeneration = false
    };
}
