using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Projects data-subject request cases from the no-tracking read context.</summary>
/// <param name="dbContext">The Admin read context.</param>
internal sealed class SubjectRequestQuery(AdminReadDbContext dbContext) : ISubjectRequestQuery
{
    /// <inheritdoc />
    public async Task<GetSubjectRequestsDto> List(CancellationToken ct)
    {
        var cases = await dbContext.SubjectRequestCases
            .OrderByDescending(subjectCase => subjectCase.OpenedAt)
            .ThenByDescending(subjectCase => subjectCase.Id)
            .Take(ISubjectRequestQuery.ListLimit)
            .ToListAsync(ct);
        return new GetSubjectRequestsDto { Items = [.. cases.Select(ToDto)] };
    }

    /// <inheritdoc />
    public async Task<GetSubjectRequestDto?> Find(Guid id, CancellationToken ct)
    {
        var subjectCase = await dbContext.SubjectRequestCases.SingleOrDefaultAsync(candidate => candidate.Id == id, ct);
        return subjectCase is null ? null : ToDto(subjectCase);
    }

    private static GetSubjectRequestDto ToDto(SubjectRequestCase subjectCase) => new()
    {
        Id = subjectCase.Id,
        Kind = subjectCase.Kind.ToString(),
        SubjectCustomerId = subjectCase.SubjectCustomerId,
        CaseReference = subjectCase.CaseReference,
        Status = subjectCase.Status.ToString(),
        ReceivedAt = subjectCase.ReceivedAt,
        OpenedBy = subjectCase.OpenedBy,
        OpenedAt = subjectCase.OpenedAt,
        VerificationMethod = subjectCase.VerificationMethod?.ToString(),
        VerificationReference = subjectCase.VerificationReference,
        VerifiedBy = subjectCase.VerifiedBy,
        VerifiedAt = subjectCase.VerifiedAt,
        ExportDeliveryCount = subjectCase.ExportDeliveryCount,
        LastExportedAt = subjectCase.LastExportedAt,
        ErasureRequestedBy = subjectCase.ErasureRequestedBy,
        ErasureRequestedAt = subjectCase.ErasureRequestedAt,
        ErasureRequestActiveStaffCount = subjectCase.ErasureRequestActiveStaffCount,
        ErasureApprovedBy = subjectCase.ErasureApprovedBy,
        ErasureApprovedAt = subjectCase.ErasureApprovedAt,
        ErasureApprovalActiveStaffCount = subjectCase.ErasureApprovalActiveStaffCount,
        RefusalReason = subjectCase.RefusalReason?.ToString(),
        ErasedDraftRevisionCount = subjectCase.ErasedDraftRevisionCount,
        RetainedFinalizedRevisionCount = subjectCase.RetainedFinalizedRevisionCount,
        CustomerAnonymized = subjectCase.CustomerAnonymized,
        ErasedBookingNoteCount = subjectCase.ErasedBookingNoteCount,
        RestrictedFinancialRecordCount = subjectCase.RestrictedFinancialRecordCount,
        RejectionReasonCode = subjectCase.RejectionReasonCode,
        ClosedAt = subjectCase.ClosedAt,
    };
}
