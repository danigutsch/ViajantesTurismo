using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <content>States an entry for an export file and reads one back with its recorded identifier.</content>
public sealed partial class DocumentDispositionEntry
{
    /// <summary>States the entry as an export file carries it.</summary>
    /// <returns>The exported entry.</returns>
    public DocumentDispositionEntryExport ToExport() => new(Id, Kind.ToString(), TargetId, DocumentLineageId, OccurredAt)
    {
        HoldBasis = HoldBasis,
        PurposeCode = PurposeCode,
        AuthorityReference = AuthorityReference,
        ActorId = ActorId,
        ReasonCode = ReasonCode,
        EffectiveFrom = EffectiveFrom,
        ReviewDueAt = ReviewDueAt,
        ExpiresAt = ExpiresAt,
        IdempotencyScope = IdempotencyScope,
        IdempotencyKey = IdempotencyKey,
        ReleaseRequestId = ReleaseRequestId,
        ActiveStaffCount = ActiveStaffCount,
        ContentSha256 = ContentSha256,
        SubjectCustomerId = SubjectCustomerId,
        SubjectRequestKind = SubjectRequestKind,
        VerificationMethod = VerificationMethod,
    };

    /// <summary>
    /// Reads an exported entry back with its recorded identifier. The entry is rebuilt through the rule that first recorded
    /// its kind and must then state exactly what the file states, so a file cannot add a field the kind does not carry.
    /// </summary>
    /// <param name="exported">The entry as the file states it.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> FromExport(DocumentDispositionEntryExport exported)
    {
        ArgumentNullException.ThrowIfNull(exported);

        if (exported.Id == Guid.Empty || !TryParseName<DocumentDispositionKind>(exported.Kind, out var kind))
        {
            return Invalid();
        }

        var rebuilt = Rebuild(kind, exported);
        if (rebuilt.IsFailure)
        {
            return rebuilt;
        }

        var entry = rebuilt.Value.RecordedAs(exported.Id);
        return entry.ToExport() == exported ? Result.Ok(entry) : Invalid();
    }

    private static Result<DocumentDispositionEntry> Rebuild(DocumentDispositionKind kind, DocumentDispositionEntryExport exported)
    {
        var lineageId = exported.DocumentLineageId ?? Guid.Empty;
        var actorId = exported.ActorId ?? string.Empty;
        var reasonCode = exported.ReasonCode ?? string.Empty;
        return kind switch
        {
            DocumentDispositionKind.HoldPlaced => HoldPlaced(new DocumentHoldPlacement(
                exported.TargetId,
                lineageId,
                exported.HoldBasis ?? string.Empty,
                exported.PurposeCode ?? string.Empty,
                exported.AuthorityReference ?? string.Empty,
                actorId,
                exported.OccurredAt,
                exported.EffectiveFrom ?? default,
                exported.ReviewDueAt ?? default,
                exported.ExpiresAt)),
            DocumentDispositionKind.HoldReleased => exported.ReleaseRequestId is { } requestId && exported.ActiveStaffCount is { } staffCount
                ? HoldReleased(exported.TargetId, lineageId, actorId, reasonCode, exported.OccurredAt, requestId, staffCount)
                : HoldReleased(exported.TargetId, lineageId, actorId, reasonCode, exported.OccurredAt),
            DocumentDispositionKind.HoldReleaseProposed => HoldReleaseProposed(new DocumentHoldReleaseProposal(
                exported.ReleaseRequestId ?? Guid.Empty,
                exported.TargetId,
                lineageId,
                actorId,
                reasonCode,
                exported.OccurredAt,
                exported.ActiveStaffCount ?? -1)),
            DocumentDispositionKind.HoldReleaseWithdrawn => HoldReleaseWithdrawn(
                exported.TargetId, lineageId, exported.ReleaseRequestId ?? Guid.Empty, actorId, exported.OccurredAt),
            DocumentDispositionKind.DraftRevisionPurged => DraftRevisionPurged(exported.TargetId, lineageId, exported.OccurredAt),
            DocumentDispositionKind.DraftRevisionErased => DraftRevisionErased(exported.TargetId, lineageId, exported.OccurredAt),
            DocumentDispositionKind.AuditRecordPurged => AuditRecordPurged(exported.TargetId, exported.DocumentLineageId, exported.OccurredAt),
            DocumentDispositionKind.IdempotencyEntryPurged => IdempotencyEntryPurged(
                exported.IdempotencyScope ?? string.Empty, exported.IdempotencyKey ?? string.Empty, exported.DocumentLineageId, exported.OccurredAt),
            DocumentDispositionKind.CustomerAnonymized => CustomerAnonymized(exported.TargetId, exported.OccurredAt),
            DocumentDispositionKind.BookingStaffTextErased => BookingStaffTextErased(exported.TargetId, exported.OccurredAt),
            DocumentDispositionKind.RevisionFinalized => RevisionFinalized(
                new DocumentFinalizationRecord(exported.TargetId, lineageId, exported.ContentSha256 ?? string.Empty, exported.OccurredAt)),
            DocumentDispositionKind.RevisionVoided => TryParseName<DocumentVoidReason>(exported.ReasonCode, out var voidReason)
                ? RevisionVoided(new DocumentVoidRecord(exported.TargetId, lineageId, voidReason, exported.OccurredAt))
                : Invalid(),
            _ => RebuildSubjectRequestChange(kind, exported),
        };
    }

    private static Result<DocumentDispositionEntry> RebuildSubjectRequestChange(DocumentDispositionKind kind, DocumentDispositionEntryExport exported)
    {
        if (ActionOf(kind) is not { } action || !TryParseName<SubjectRequestKind>(exported.SubjectRequestKind, out var requestKind))
        {
            return Invalid();
        }

        IdentityVerificationMethod? method = null;
        if (exported.VerificationMethod is not null)
        {
            if (!TryParseName<IdentityVerificationMethod>(exported.VerificationMethod, out var parsedMethod))
            {
                return Invalid();
            }

            method = parsedMethod;
        }

        SubjectRequestRefusalReason? refusal = null;
        if (action == SubjectRequestAction.ErasureRefused)
        {
            if (!TryParseName<SubjectRequestRefusalReason>(exported.ReasonCode, out var parsedRefusal))
            {
                return Invalid();
            }

            refusal = parsedRefusal;
        }

        return SubjectRequestChanged(new SubjectRequestRecordedChange(
            exported.TargetId, exported.SubjectCustomerId ?? Guid.Empty, requestKind, action, exported.ActorId ?? string.Empty, exported.OccurredAt)
        {
            ActiveStaffCount = exported.ActiveStaffCount,
            VerificationMethod = method,
            RefusalReason = refusal,
            RejectionReasonCode = action == SubjectRequestAction.Rejected ? exported.ReasonCode : null,
        });
    }

    private static SubjectRequestAction? ActionOf(DocumentDispositionKind kind) => kind switch
    {
        DocumentDispositionKind.SubjectRequestOpened => SubjectRequestAction.Opened,
        DocumentDispositionKind.SubjectIdentityVerified => SubjectRequestAction.IdentityVerified,
        DocumentDispositionKind.SubjectAccessExportDelivered => SubjectRequestAction.ExportDelivered,
        DocumentDispositionKind.SubjectErasureRequested => SubjectRequestAction.ErasureRequested,
        DocumentDispositionKind.SubjectErasureCompleted => SubjectRequestAction.ErasureCompleted,
        DocumentDispositionKind.SubjectErasureRefused => SubjectRequestAction.ErasureRefused,
        DocumentDispositionKind.SubjectRequestRejected => SubjectRequestAction.Rejected,
        _ => null,
    };

    // A name the enumeration defines, written exactly as defined; a number or another casing is not a name.
    private static bool TryParseName<TEnum>(string? name, out TEnum value)
        where TEnum : struct, Enum =>
        Enum.TryParse(name, ignoreCase: false, out value) && string.Equals(value.ToString(), name, StringComparison.Ordinal) && Enum.IsDefined(value);

    private DocumentDispositionEntry RecordedAs(Guid id) => new(Kind, TargetId, DocumentLineageId, OccurredAt)
    {
        Id = id,
        HoldBasis = HoldBasis,
        PurposeCode = PurposeCode,
        AuthorityReference = AuthorityReference,
        ActorId = ActorId,
        ReasonCode = ReasonCode,
        EffectiveFrom = EffectiveFrom,
        ReviewDueAt = ReviewDueAt,
        ExpiresAt = ExpiresAt,
        IdempotencyScope = IdempotencyScope,
        IdempotencyKey = IdempotencyKey,
        ReleaseRequestId = ReleaseRequestId,
        ActiveStaffCount = ActiveStaffCount,
        ContentSha256 = ContentSha256,
        SubjectCustomerId = SubjectCustomerId,
        SubjectRequestKind = SubjectRequestKind,
        VerificationMethod = VerificationMethod,
    };
}
