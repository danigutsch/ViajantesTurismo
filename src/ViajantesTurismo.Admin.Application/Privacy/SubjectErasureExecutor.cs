using ViajantesTurismo.Admin.Application.Documents.Holds;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Carries out an approved erasure inside the caller's transaction: it checks the approver under the staffing rule,
/// locates the subject's records, checks every linked lineage for a disposition hold once, and erases only what the plan
/// allows. A held lineage refuses the erasure; an unknown hold state faults instead of erasing.
/// </summary>
/// <param name="records">The subject record store.</param>
/// <param name="holdGate">The disposition hold check.</param>
public sealed class SubjectErasureExecutor(ISubjectRecordStore records, DocumentHoldGate holdGate)
{
    /// <summary>Approves and carries out the pending erasure of a case.</summary>
    /// <param name="subjectCase">The case awaiting approval.</param>
    /// <param name="approverId">The authenticated approver.</param>
    /// <param name="at">The UTC decision instant.</param>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>Success, or the typed reason the approval was refused before anything changed.</returns>
    /// <exception cref="SharedKernel.DispositionHold.DispositionHoldStateUnknownException">Thrown when hold state cannot be determined.</exception>
    public async Task<Result> Approve(SubjectRequestCase subjectCase, string approverId, DateTimeOffset at, ActiveStaff staffing, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);

        var allowed = subjectCase.EnsureCanApproveErasure(approverId, staffing);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var inventory = await records.Locate(subjectCase.SubjectCustomerId, ct);
        var held = await holdGate.FindHeldLineages(inventory.DocumentLineageIds, ct);
        var plan = SubjectErasurePlan.For(inventory, held);
        var erased = plan.Refusal is null && plan.DraftRevisionIds.Count > 0
            ? await records.EraseUnfinalizedDocumentRevisions(plan.DraftRevisionIds, ct)
            : 0;
        return subjectCase.ApproveErasure(approverId, at, staffing, plan.Complete(erased));
    }
}
