using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>
/// The values of a data-subject request case that the disposition history records. The references to the restricted case
/// and evidence records, the receipt date and the outcome counts are not among them.
/// </summary>
/// <param name="Id">The case.</param>
/// <param name="Kind">The right the subject exercises.</param>
/// <param name="SubjectCustomerId">The subject.</param>
/// <param name="Status">The current status.</param>
/// <param name="OpenedBy">Who opened the case.</param>
/// <param name="OpenedAt">When the case was opened.</param>
/// <param name="VerificationMethod">How the identity was verified.</param>
/// <param name="VerifiedBy">Who verified the identity.</param>
/// <param name="VerifiedAt">When the identity was verified.</param>
/// <param name="ExportDeliveryCount">How many times the export was delivered.</param>
/// <param name="LastExportedAt">When the export was last delivered.</param>
/// <param name="ErasureRequestedBy">Who requested the erasure.</param>
/// <param name="ErasureRequestedAt">When the erasure was requested.</param>
/// <param name="ErasureRequestActiveStaffCount">The active staff count at the request.</param>
/// <param name="ErasureApprovedBy">Who approved the erasure.</param>
/// <param name="ErasureApprovedAt">When the erasure was approved.</param>
/// <param name="ErasureApprovalActiveStaffCount">The active staff count at the approval.</param>
/// <param name="RefusalReason">The retention exception that refused the erasure.</param>
/// <param name="RejectionReasonCode">The reason code of a rejected case.</param>
/// <param name="ClosedAt">When the case was closed.</param>
internal sealed record SubjectRequestLifecycle(
    Guid Id,
    string Kind,
    Guid SubjectCustomerId,
    string Status,
    string OpenedBy,
    DateTimeOffset OpenedAt,
    string? VerificationMethod,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    int ExportDeliveryCount,
    DateTimeOffset? LastExportedAt,
    string? ErasureRequestedBy,
    DateTimeOffset? ErasureRequestedAt,
    int? ErasureRequestActiveStaffCount,
    string? ErasureApprovedBy,
    DateTimeOffset? ErasureApprovedAt,
    int? ErasureApprovalActiveStaffCount,
    string? RefusalReason,
    string? RejectionReasonCode,
    DateTimeOffset? ClosedAt)
{
    /// <summary>Reads the recorded values of a case from its read model.</summary>
    /// <param name="subjectCase">The case.</param>
    /// <returns>The recorded values.</returns>
    public static SubjectRequestLifecycle Of(GetSubjectRequestDto subjectCase)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);

        return new SubjectRequestLifecycle(
            subjectCase.Id,
            subjectCase.Kind,
            subjectCase.SubjectCustomerId,
            subjectCase.Status,
            subjectCase.OpenedBy,
            subjectCase.OpenedAt,
            subjectCase.VerificationMethod,
            subjectCase.VerifiedBy,
            subjectCase.VerifiedAt,
            subjectCase.ExportDeliveryCount,
            subjectCase.LastExportedAt,
            subjectCase.ErasureRequestedBy,
            subjectCase.ErasureRequestedAt,
            subjectCase.ErasureRequestActiveStaffCount,
            subjectCase.ErasureApprovedBy,
            subjectCase.ErasureApprovedAt,
            subjectCase.ErasureApprovalActiveStaffCount,
            subjectCase.RefusalReason,
            subjectCase.RejectionReasonCode,
            subjectCase.ClosedAt);
    }
}
