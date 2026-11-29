using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.ApiServiceTests.Privacy;

/// <summary>Projects the in-memory cases the way the read context does, for the fields the endpoint tests read.</summary>
internal sealed class InMemorySubjectRequestQuery(InMemorySubjectRequestCaseStore store) : ISubjectRequestQuery
{
    /// <inheritdoc />
    public Task<GetSubjectRequestsDto> List(CancellationToken ct) =>
        Task.FromResult(new GetSubjectRequestsDto { Items = [.. store.Cases.Reverse().Select(ToDto)] });

    /// <inheritdoc />
    public Task<GetSubjectRequestDto?> Find(Guid id, CancellationToken ct) =>
        Task.FromResult(store.Cases.SingleOrDefault(subjectCase => subjectCase.Id == id) is { } found ? ToDto(found) : null);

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
        ExportDeliveryCount = subjectCase.ExportDeliveryCount,
        ErasureApprovedBy = subjectCase.ErasureApprovedBy,
        ErasureApprovalActiveStaffCount = subjectCase.ErasureApprovalActiveStaffCount,
        RefusalReason = subjectCase.RefusalReason?.ToString(),
        ErasedDraftRevisionCount = subjectCase.ErasedDraftRevisionCount,
        RetainedFinalizedRevisionCount = subjectCase.RetainedFinalizedRevisionCount,
        CustomerAnonymized = subjectCase.CustomerAnonymized,
        ErasedBookingNoteCount = subjectCase.ErasedBookingNoteCount,
        RestrictedFinancialRecordCount = subjectCase.RestrictedFinancialRecordCount,
    };
}
