using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Shares the release steps of the release request, approval and withdrawal handlers.</summary>
internal static class DocumentHoldRelease
{
    private const string ReleasingActorParameter = "releasedBy";
    private const string ReasonCodeParameter = "reasonCode";
    private const string ReleaseLockPrefix = "admin:document-hold-release:";

    /// <summary>Returns the transaction lock that serializes every release request, approval and withdrawal of one hold.</summary>
    /// <param name="holdId">The hold identifier.</param>
    /// <returns>The lock key.</returns>
    public static string LockFor(Guid holdId) => string.Concat(ReleaseLockPrefix, holdId.ToString("N"));

    /// <summary>Validates an opaque release reason code with the domain rule.</summary>
    /// <param name="reasonCode">The submitted reason code.</param>
    /// <returns>Success, or a validation failure that does not echo the value.</returns>
    public static Result ValidateReasonCode(string? reasonCode) =>
        DocumentHoldReleaseRequest.IsValidReasonCode(reasonCode) ? Result.Ok() : DocumentHoldErrors.InvalidField(ReasonCodeParameter);

    /// <summary>Releases the hold for an approved request and records the release in the audit trail.</summary>
    /// <param name="hold">The tracked hold.</param>
    /// <param name="request">The approved request.</param>
    /// <param name="documentId">The document revision the caller named.</param>
    /// <param name="auditContext">The trusted actor and correlation of the deciding actor.</param>
    /// <param name="auditWriter">The audit writer that saves the release and its evidence together.</param>
    /// <param name="history">The disposition history that records the release in the same save.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The released hold, or the audit failure; any failure rolls the release back with the transaction.</returns>
    public static async Task<Result<Hold>> Complete(
        Hold hold,
        DocumentHoldReleaseRequest request,
        Guid documentId,
        DocumentAuditContext auditContext,
        DocumentAuditWriter auditWriter,
        IDocumentDispositionHistoryStore history,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (request is not { IsPending: false, ApprovedBy: { } approver, ApprovedAt: { } approvedAt })
        {
            throw new InvalidOperationException("Only an approved release request can release a hold.");
        }

        try
        {
            hold.Release(approver, request.ReasonCode, approvedAt);
        }
        catch (ArgumentException invalid) when (string.Equals(invalid.ParamName, ReleasingActorParameter, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Releasing a hold requires an authenticated opaque actor identifier.", invalid);
        }

        history.Add(DocumentDispositionHistoryRecords.Released(hold, request.DocumentLineageId));

        var audit = await auditWriter.AddHold(
            auditContext,
            DocumentAuditOperation.ReleaseHold,
            documentId,
            hold.Id,
            hold.Basis.ToString(),
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldRelease,
            ct);
        return audit.IsFailure ? audit.ConvertError<Hold>() : Result.Ok(hold);
    }

    /// <summary>Defers the metadata-only rejection audit of a release request, approval or withdrawal and returns the rejection.</summary>
    /// <param name="rejection">The rejection to return.</param>
    /// <param name="command">The command that carries the deferred audit.</param>
    /// <param name="documentId">The document revision the command named.</param>
    /// <param name="holdId">The hold the command named.</param>
    /// <param name="lineageId">The resolved lineage, when known.</param>
    /// <param name="reasonCode">The audit reason code.</param>
    /// <param name="hold">The resolved hold, when known.</param>
    /// <returns>The rejection.</returns>
    public static Result<Hold> DeferRejection(
        Result<Hold> rejection,
        DocumentRejectionAuditedCommand<Result<Hold>> command,
        Guid documentId,
        Guid holdId,
        Guid? lineageId,
        DocumentAuditReasonCode reasonCode,
        Hold? hold = null)
    {
        command.DeferRejectionAudit(new DocumentRejectionAudit(
            reasonCode,
            DocumentId: lineageId is null ? null : documentId,
            DocumentLineageId: lineageId,
            HoldBasis: hold?.Basis.ToString(),
            HoldId: holdId));
        return rejection;
    }
}
