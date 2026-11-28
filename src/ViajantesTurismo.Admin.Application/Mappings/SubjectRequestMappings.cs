using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps data-subject request contract values to domain values and subject records to the access export.</summary>
internal static class SubjectRequestMappings
{
    /// <summary>Parses a contract request kind; numbers and unknown names are rejected.</summary>
    /// <param name="value">The submitted kind.</param>
    /// <param name="kind">The parsed kind.</param>
    /// <returns><see langword="true" /> when the kind is known.</returns>
    public static bool TryParseKind(string? value, out SubjectRequestKind kind)
    {
        (var known, kind) = value switch
        {
            ContractConstants.SubjectRequestKindAccess => (true, SubjectRequestKind.Access),
            ContractConstants.SubjectRequestKindErasure => (true, SubjectRequestKind.Erasure),
            _ => (false, default),
        };
        return known;
    }

    /// <summary>Parses a contract verification method; numbers and unknown names are rejected.</summary>
    /// <param name="value">The submitted method.</param>
    /// <param name="method">The parsed method.</param>
    /// <returns><see langword="true" /> when the method is known.</returns>
    public static bool TryParseMethod(string? value, out IdentityVerificationMethod method)
    {
        (var known, method) = value switch
        {
            ContractConstants.SubjectVerificationKnownContactChannel => (true, IdentityVerificationMethod.KnownContactChannel),
            ContractConstants.SubjectVerificationIdentityDocumentSighted => (true, IdentityVerificationMethod.IdentityDocumentSighted),
            ContractConstants.SubjectVerificationRepresentativeAuthority => (true, IdentityVerificationMethod.RepresentativeAuthority),
            _ => (false, default),
        };
        return known;
    }

    /// <summary>Builds the access export from the subject's records.</summary>
    /// <param name="caseId">The case the export fulfils.</param>
    /// <param name="inventory">The subject's records.</param>
    /// <param name="generatedAt">When the export was generated.</param>
    /// <returns>The export.</returns>
    public static GetSubjectAccessExportDto ToExport(Guid caseId, SubjectRecordInventory inventory, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        return new GetSubjectAccessExportDto
        {
            CaseId = caseId,
            SubjectCustomerId = inventory.CustomerId,
            GeneratedAt = generatedAt,
            Documents =
            [
                .. inventory.Documents
                    .OrderBy(document => document.CreatedAt)
                    .ThenBy(document => document.Revision)
                    .Select(document => new GetSubjectDocumentExportDto
                    {
                        DocumentId = document.DocumentId,
                        DocumentLineageId = document.DocumentLineageId,
                        BookingId = document.BookingId,
                        Type = document.Type.ToString(),
                        Status = document.Status.ToString(),
                        Revision = document.Revision,
                        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(document.CreatedAt, DateTimeKind.Utc)),
                        FinalizedAt = document.FinalizedAt is { } finalizedAt
                            ? new DateTimeOffset(DateTime.SpecifyKind(finalizedAt, DateTimeKind.Utc))
                            : null,
                    }),
            ],
        };
    }
}
