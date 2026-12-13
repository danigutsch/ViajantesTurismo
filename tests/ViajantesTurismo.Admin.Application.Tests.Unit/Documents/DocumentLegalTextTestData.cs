using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds legal text and clause entries for contract legal text tests.</summary>
internal static class DocumentLegalTextTestData
{
    /// <summary>Creates a valid clause with a heading and text derived from its identifier.</summary>
    public static DocumentLegalClause Clause(string id) =>
        DocumentLegalClause.Create(id, $"Heading {id}", $"Clause text for {id}.").Value;

    /// <summary>Creates legal text for the Brazilian jurisdiction in English, defaulting to one counsel-approved clause.</summary>
    public static Result<DocumentLegalText> Create(
        string version = "BR-en-1",
        IEnumerable<DocumentLegalClause>? clauses = null,
        DocumentLegalTextApprovalState approvalState = DocumentLegalTextApprovalState.CounselApproved,
        string locale = "en") =>
        DocumentLegalText.Create("BR", locale, version, "Legal terms", clauses ?? [Clause("governing-law")], approvalState);
}
