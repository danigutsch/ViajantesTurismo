using JetBrains.Annotations;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// A document for a booking or a tour. Its lineage holds the revisions and their review lifecycle; the travel document adds
/// who the document is about and for, what staff must acknowledge, and what a restore replay may re-establish.
/// </summary>
public sealed class TravelDocument : IAggregateRoot<Guid>
{
    private const string ArtifactMediaType = "text/html; charset=utf-8";
    private const string ArtifactRetentionPolicyId = "DOC-RET-1.0";
    private const string ReviewedReason = "staff-decision";

    private static readonly TimeSpan DraftRetention = TimeSpan.FromDays(DocumentLimits.DraftRetentionDays);

    private readonly List<IDomainEvent> _domainEvents = [];
    private readonly List<TravelDocumentRevision> _revisions = [];
    private DocumentLineage? _lineage;

    private TravelDocument(DocumentLineage lineage, DocumentType type, DocumentAudience audience)
    {
        Id = lineage.Id;
        BookingId = type.BelongsToTour() ? null : lineage.SourceId;
        TourId = type.BelongsToTour() ? lineage.SourceId : null;
        Type = type;
        Audience = audience;
        _lineage = lineage;
    }

    [UsedImplicitly]
    private TravelDocument()
    {
    }

    /// <summary>Gets the identity shared with the document lineage.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the booking of the document, or null for a tour document.</summary>
    public Guid? BookingId
    {
        get; private init;
    }

    /// <summary>Gets the tour of the document, or null for a booking document.</summary>
    public Guid? TourId
    {
        get; private init;
    }

    /// <summary>Gets the document type.</summary>
    public DocumentType Type
    {
        get; private init;
    }

    /// <summary>Gets whom the document is for.</summary>
    public DocumentAudience Audience
    {
        get; private init;
    }

    /// <summary>Gets whether only the payment instruction workflow may review, finalize, void and regenerate the document.</summary>
    public bool RequiresPaymentInstructionWorkflow => Type == DocumentType.PaymentInstructions;

    /// <summary>Gets the revisions with their content, review evidence, lifecycle and artifact provenance.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the document was read without its lineage.</exception>
    public DocumentLineage Lineage =>
        _lineage ?? throw new InvalidOperationException("The travel document was read without its lineage.");

    /// <summary>Gets the version of the stored document that the caller observed, or zero before it is stored.</summary>
    public long Version
    {
        get; private set;
    }

    /// <summary>Gets the travel facts of the revisions.</summary>
    public IReadOnlyList<TravelDocumentRevision> Revisions => _revisions.AsReadOnly();

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => _domainEvents.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>Starts a document with its first generated revision.</summary>
    /// <param name="id">The document identity.</param>
    /// <param name="type">The document type, which decides whether the source is a booking or a tour.</param>
    /// <param name="audience">Whom the document is for.</param>
    /// <param name="draft">The generated content and its facts.</param>
    /// <param name="createdAt">When the content was generated.</param>
    /// <param name="auditContext">Who generated it.</param>
    /// <returns>The document, or a validation failure.</returns>
    public static Result<TravelDocument> Create(
        Guid id,
        DocumentType type,
        DocumentAudience audience,
        TravelDocumentDraft draft,
        DateTimeOffset createdAt,
        DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(auditContext);

        if (!Enum.IsDefined(type))
        {
            return DocumentErrors.InvalidValue("documentType").ConvertError<TravelDocument>();
        }

        if (!Enum.IsDefined(audience))
        {
            return DocumentErrors.InvalidValue("documentAudience").ConvertError<TravelDocument>();
        }

        var validation = draft.CheckFor(type);
        if (validation.IsFailure)
        {
            return validation.ConvertError<TravelDocument>();
        }

        var lineage = DocumentLineage.Create(
            id, draft.Origin, draft.Content, DocumentReviewLanes.SingleReviewer, DraftRetention, auditContext.At(createdAt));
        if (lineage.IsFailure)
        {
            return lineage.ConvertError<DocumentLineage, TravelDocument>();
        }

        var document = new TravelDocument(lineage.Value, type, audience);
        document._revisions.Add(new TravelDocumentRevision(
            lineage.Value.Revisions[0].Id, id, draft, DocumentManualReviewReasons.None));
        return Result.Ok(document);
    }

    /// <summary>Connects a stored document to its stored lineage.</summary>
    /// <param name="lineage">The lineage with the identity of this document.</param>
    /// <param name="version">The stored version the caller observed.</param>
    /// <exception cref="ArgumentException">Thrown when the lineage belongs to another document.</exception>
    public void Attach(DocumentLineage lineage, long version)
    {
        ArgumentNullException.ThrowIfNull(lineage);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        if (lineage.Id != Id)
        {
            throw new ArgumentException("The lineage belongs to another document.", nameof(lineage));
        }

        _lineage = lineage;
        Version = version;
    }

    /// <summary>Returns the sealed bytes of the revisions finalized in this unit of work that persistence has not stored yet.</summary>
    /// <returns>The bytes with the revisions that sealed them.</returns>
    public IReadOnlyList<PendingDocumentArtifact> PendingArtifacts() =>
        [.. _revisions.Select(static revision => revision.PendingArtifact()).OfType<PendingDocumentArtifact>()];

    /// <summary>Records that persistence stored the sealed bytes of every pending artifact, so none is stored twice.</summary>
    public void ArtifactsStored()
    {
        foreach (var revision in _revisions)
        {
            revision.ArtifactStored();
        }
    }

    /// <summary>Returns the travel facts of a revision.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <returns>The facts, or null when the document has no such revision.</returns>
    public TravelDocumentRevision? GetFacts(Guid revisionId) => _revisions.Find(revision => revision.Id == revisionId);

    /// <summary>Adds a newly generated revision that replaces an existing one once it is finalized.</summary>
    /// <param name="replacesRevisionId">The revision to replace.</param>
    /// <param name="draft">The generated content and its facts.</param>
    /// <param name="createdAt">When the content was generated.</param>
    /// <param name="auditContext">Who generated it.</param>
    /// <returns>The new revision, or why the revision cannot be regenerated.</returns>
    public Result<DocumentRevision> Regenerate(
        Guid replacesRevisionId, TravelDocumentDraft draft, DateTimeOffset createdAt, DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(auditContext);

        var validation = draft.CheckFor(Type);
        if (validation.IsFailure)
        {
            return validation.ConvertError<DocumentRevision>();
        }

        if (Lineage.GetRevision(replacesRevisionId) is not { } replaced || GetFacts(replacesRevisionId) is not { } replacedFacts)
        {
            return DocumentErrors.DocumentNotFound().ConvertError<DocumentRevision>();
        }

        var regenerated = Lineage.Regenerate(replacesRevisionId, draft.Origin, draft.Content, DraftRetention, auditContext.At(createdAt));
        if (regenerated.IsSuccess)
        {
            var reasons = ClassifyChanges(replaced.Origin, replacedFacts, draft.Origin);
            _revisions.Add(new TravelDocumentRevision(regenerated.Value.Id, Id, draft, reasons));
        }

        return regenerated;
    }

    /// <summary>Replaces the value of an editable field during review. Editing a revision that is not in review puts it in review.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="fieldId">The field.</param>
    /// <param name="value">The staff value.</param>
    /// <param name="editedAt">When the field was edited.</param>
    /// <param name="auditContext">Who edited it.</param>
    /// <returns>A success, or why the field cannot be edited.</returns>
    public Result EditField(Guid revisionId, string fieldId, string value, DateTimeOffset editedAt, DocumentAuditContext auditContext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldId);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(auditContext);

        if (Lineage.GetRevision(revisionId) is not { } revision)
        {
            return DocumentErrors.DocumentNotFound();
        }

        var context = auditContext.At(editedAt);
        if (revision.FinalizedAt is null)
        {
            var editable = CheckEdit(revision, fieldId, value);
            if (editable.IsFailure)
            {
                return editable;
            }

            if (CanBeginReview(revision))
            {
                _ = Lineage.BeginReview(revisionId, context);
            }
        }

        return Lineage.EditField(revisionId, fieldId, value, context);
    }

    /// <summary>Accepts the source or template changes of a regenerated revision, which an approval requires.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="auditContext">Who acknowledged the changes.</param>
    /// <returns>A success, or why there is nothing to acknowledge.</returns>
    public Result AcknowledgeChanges(Guid revisionId, DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(auditContext);

        if (Lineage.GetRevision(revisionId) is not { } revision || GetFacts(revisionId) is not { } facts)
        {
            return DocumentErrors.DocumentNotFound();
        }

        var inReview = Lineage.CheckApprovable(revisionId);
        if (inReview.IsFailure)
        {
            return inReview;
        }

        if (!facts.RequiresManualReview)
        {
            return DocumentErrors.NoManualReviewPending();
        }

        facts.AcknowledgeChanges();
        _domainEvents.Add(new DocumentChangesAcknowledgedDomainEvent(
            auditContext.ActorId, auditContext.CorrelationId, revisionId, BookingId, TourId, revision.Number));
        return Result.Ok();
    }

    /// <summary>Approves the content under review while its source and template are unchanged and nothing awaits acknowledgement.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="currentOrigin">The source and template as they are now.</param>
    /// <param name="approvedAt">When the content was approved.</param>
    /// <param name="auditContext">Who approved it.</param>
    /// <returns>A success, or why the revision cannot be approved.</returns>
    public Result Approve(Guid revisionId, DocumentOrigin currentOrigin, DateTimeOffset approvedAt, DocumentAuditContext auditContext) =>
        ApproveRevision(revisionId, currentOrigin, approvedAt, auditContext, acknowledgeChanges: false);

    /// <summary>
    /// Approves the content under review and, in the same step, acknowledges the source or template changes that a regenerated
    /// revision carries, so that approval is the one decision on those changes. Nothing changes when the approval is refused.
    /// </summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="currentOrigin">The source and template as they are now.</param>
    /// <param name="approvedAt">When the content was approved.</param>
    /// <param name="auditContext">Who approved and acknowledged it.</param>
    /// <returns>A success, or why the revision cannot be approved.</returns>
    public Result ApproveAcknowledgingChanges(Guid revisionId, DocumentOrigin currentOrigin, DateTimeOffset approvedAt, DocumentAuditContext auditContext) =>
        ApproveRevision(revisionId, currentOrigin, approvedAt, auditContext, acknowledgeChanges: true);

    private Result ApproveRevision(Guid revisionId, DocumentOrigin currentOrigin, DateTimeOffset approvedAt, DocumentAuditContext auditContext, bool acknowledgeChanges)
    {
        ArgumentNullException.ThrowIfNull(currentOrigin);
        ArgumentNullException.ThrowIfNull(auditContext);

        if (Lineage.GetRevision(revisionId) is not { } revision || GetFacts(revisionId) is not { } facts)
        {
            return DocumentErrors.DocumentNotFound();
        }

        var inReview = Lineage.CheckApprovable(revisionId);
        if (inReview.IsFailure)
        {
            return inReview;
        }

        var freshness = revision.CheckOrigin(currentOrigin);
        if (freshness.IsFailure)
        {
            return freshness;
        }

        var acknowledging = facts.RequiresManualReview && acknowledgeChanges;
        if (facts.RequiresManualReview && !acknowledging)
        {
            return DocumentErrors.ManualReviewRequired();
        }

        if (acknowledging)
        {
            facts.AcknowledgeChanges();
            _domainEvents.Add(new DocumentChangesAcknowledgedDomainEvent(
                auditContext.ActorId, auditContext.CorrelationId, revisionId, BookingId, TourId, revision.Number));
        }

        var approved = Lineage.Approve(
            revisionId, revision.Review.Revision, DocumentReviewLanes.Approval, ReviewedReason, currentOrigin, auditContext.At(approvedAt));
        if (approved.IsFailure && acknowledging)
        {
            facts.ReinstateManualReview();
            _domainEvents.RemoveAt(_domainEvents.Count - 1);
        }

        return approved;
    }

    /// <summary>Returns a revision in review, or an approved one, for changes.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="requestedAt">When the changes were requested.</param>
    /// <param name="auditContext">Who requested them.</param>
    /// <returns>A success, or why the revision cannot be returned.</returns>
    public Result RequestChanges(Guid revisionId, DateTimeOffset requestedAt, DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(auditContext);
        return Lineage.GetRevision(revisionId) is { } revision
            ? Lineage.RequestChanges(revisionId, revision.Review.Revision, ReviewedReason, auditContext.At(requestedAt))
            : DocumentErrors.DocumentNotFound();
    }

    /// <summary>Takes back an approval: a finalized revision is voided, an approved one is returned for changes.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="withdrawnAt">When the approval was withdrawn.</param>
    /// <param name="auditContext">Who withdrew it.</param>
    /// <returns>A success, or why the approval cannot be withdrawn.</returns>
    public Result WithdrawApproval(Guid revisionId, DateTimeOffset withdrawnAt, DocumentAuditContext auditContext) =>
        Lineage.GetRevision(revisionId) is { IsFinalized: true }
            ? Void(revisionId, DocumentVoidReason.ApprovalWithdrawn, withdrawnAt, auditContext)
            : RequestChanges(revisionId, withdrawnAt, auditContext);

    /// <summary>Seals the approved revision with the rendered artifact and keeps the artifact bytes.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="artifact">The artifact to keep.</param>
    /// <param name="currentOrigin">The source and template as they are now.</param>
    /// <param name="finalizedAt">When the revision was finalized.</param>
    /// <param name="auditContext">Who finalized it.</param>
    /// <returns>A success, or why the revision cannot be finalized.</returns>
    public Result Finalize(
        Guid revisionId,
        RenderedDocumentArtifact artifact,
        DocumentOrigin currentOrigin,
        DateTimeOffset finalizedAt,
        DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        ArgumentNullException.ThrowIfNull(currentOrigin);
        ArgumentNullException.ThrowIfNull(auditContext);

        var sealable = Lineage.CheckSealable(revisionId);
        return sealable.IsSuccess
            ? Seal(Lineage.GetRevision(revisionId)!, artifact, currentOrigin, auditContext.At(finalizedAt))
            : sealable;
    }

    /// <summary>Withdraws a finalized revision with a classified reason.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="reason">The classified reason.</param>
    /// <param name="voidedAt">When the revision was voided.</param>
    /// <param name="auditContext">Who voided it.</param>
    /// <returns>A success, or why the revision cannot be voided.</returns>
    public Result Void(Guid revisionId, DocumentVoidReason reason, DateTimeOffset voidedAt, DocumentAuditContext auditContext)
    {
        ArgumentNullException.ThrowIfNull(auditContext);

        return Lineage.GetRevision(revisionId) switch
        {
            null => DocumentErrors.DocumentNotFound(),
            { IsFinalized: true } when !Enum.IsDefined(reason) => DocumentErrors.VoidReasonInvalid(),
            _ => Lineage.Void(revisionId, reason.ToString(), auditContext.At(voidedAt)),
        };
    }

    /// <summary>Tells a reviewer what changed since the revision was generated.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <param name="currentSourceVersion">The version of the source as it is now, or none when the source cannot be read.</param>
    /// <returns>The warnings; none outside an active review and for payment instructions, which check their own sources.</returns>
    public DocumentReviewFreshnessWarnings AssessReviewFreshness(Guid revisionId, Option<string> currentSourceVersion)
    {
        if (!CanAssessReviewFreshness(revisionId))
        {
            return DocumentReviewFreshnessWarnings.None;
        }

        var revision = Lineage.GetRevision(revisionId)!;
        var warnings = DocumentTemplates.Registry.IsCurrent(revision.Origin.TemplateId, revision.Origin.TemplateVersion)
            ? DocumentReviewFreshnessWarnings.None
            : DocumentReviewFreshnessWarnings.TemplateChanged;
        if (!currentSourceVersion.TryGetValue(out var version))
        {
            return warnings | DocumentReviewFreshnessWarnings.SourceUnavailable;
        }

        var current = revision.Origin with
        {
            SourceVersion = version
        };
        return revision.CheckOrigin(current).IsFailure
            ? warnings | DocumentReviewFreshnessWarnings.SourceChanged
            : warnings;
    }

    /// <summary>Gets whether a reviewer still needs to know that the source or template changed.</summary>
    /// <param name="revisionId">The revision.</param>
    /// <returns>Whether the revision is under review or approved, outside the payment instruction workflow.</returns>
    public bool CanAssessReviewFreshness(Guid revisionId) =>
        !RequiresPaymentInstructionWorkflow &&
        Lineage.GetRevision(revisionId) is { Status: DocumentLifecycleStatus.InReview or DocumentLifecycleStatus.Approved };

    /// <summary>Describes a finalized revision for the disposition history: identifiers, the content digest and the time.</summary>
    /// <param name="revisionId">The finalized revision.</param>
    /// <returns>The entry, or a failure when the revision is absent or not finalized.</returns>
    public Result<DocumentDispositionEntry> DescribeFinalization(Guid revisionId) =>
        Lineage.GetRevision(revisionId) is { FinalizedAt: { } finalizedAt, Artifact: { } artifact }
            ? DocumentDispositionEntry.RevisionFinalized(new DocumentFinalizationRecord(revisionId, Id, artifact.Sha256, finalizedAt))
            : DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>();

    /// <summary>Describes a voided revision for the disposition history: identifiers, the classified reason and the time.</summary>
    /// <param name="revisionId">The voided revision.</param>
    /// <returns>The entry, or a failure when the revision is absent or not voided.</returns>
    public Result<DocumentDispositionEntry> DescribeVoid(Guid revisionId) =>
        Lineage.GetRevision(revisionId) is { Status: DocumentLifecycleStatus.Voided } revision &&
        Enum.TryParse<DocumentVoidReason>(revision.VoidReason, ignoreCase: false, out var reason)
            ? DocumentDispositionEntry.RevisionVoided(new DocumentVoidRecord(revisionId, Id, reason, revision.UpdatedAt))
            : DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>();

    /// <summary>
    /// Seals a restored draft again as the disposition history recorded it, or marks the document for regeneration when the
    /// restore cannot reproduce the recorded artifact. The replay records its own audit evidence, so no lifecycle entry remains.
    /// </summary>
    /// <param name="finalization">The recorded finalization.</param>
    /// <param name="artifact">The artifact rendered from the restored draft, or null when it could not be rendered.</param>
    /// <returns>What the replay did.</returns>
    public DocumentReplayOutcome RestoreFinalization(DocumentFinalizationRecord finalization, RenderedDocumentArtifact? artifact)
    {
        ArgumentNullException.ThrowIfNull(finalization);

        var revision = Lineage.GetRevision(finalization.RevisionId);
        if (revision?.Artifact is { } existing)
        {
            return string.Equals(existing.Sha256, finalization.ContentSha256, StringComparison.Ordinal)
                ? DocumentReplayOutcome.AlreadyApplied
                : DocumentReplayOutcome.Missing;
        }

        var context = DocumentAuditContext.RestoreReplay(finalization.RevisionId).At(finalization.FinalizedAt);
        if (revision is null || artifact is null ||
            !string.Equals(DocumentArtifactDigest.ComputeSha256(artifact.Content), finalization.ContentSha256, StringComparison.Ordinal))
        {
            if (Lineage.RegenerationRequiredRevisionId != finalization.RevisionId)
            {
                Lineage.RequireRegeneration(finalization.RevisionId, context);
                Lineage.ClearPendingAuditEntries();
            }

            return DocumentReplayOutcome.RegenerationRequired;
        }

        if (revision.Number <= Lineage.HighestFinalizedRevision)
        {
            return DocumentReplayOutcome.Missing;
        }

        var restored = SealAgain(revision, artifact, context);
        Lineage.ClearPendingAuditEntries();
        return restored.IsSuccess ? DocumentReplayOutcome.Applied : DocumentReplayOutcome.Missing;
    }

    /// <summary>Voids a restored revision again as the disposition history recorded it.</summary>
    /// <param name="voided">The recorded void.</param>
    /// <returns>What the replay did.</returns>
    public DocumentReplayOutcome RestoreVoid(DocumentVoidRecord voided)
    {
        ArgumentNullException.ThrowIfNull(voided);

        var revision = Lineage.GetRevision(voided.RevisionId);
        if (revision is null || revision.Status == DocumentLifecycleStatus.Voided)
        {
            return DocumentReplayOutcome.AlreadyApplied;
        }

        if (revision.FinalizedAt is null)
        {
            // WHY: A revision marked for regeneration was finalized at the source and could not be sealed here, so there is nothing to void.
            return Lineage.RegenerationRequiredRevisionId == revision.Id
                ? DocumentReplayOutcome.AlreadyApplied
                : DocumentReplayOutcome.Missing;
        }

        if (!Enum.IsDefined(voided.Reason))
        {
            return DocumentReplayOutcome.Missing;
        }

        // WHY: The source voided the revision before a newer finalization of the same instant, which this replay may have applied first.
        // The lifecycle itself never voids a superseded revision, so the recorded state is restored instead.
        var snapshot = Lineage.Snapshot();
        _lineage = DocumentLineage.Restore(snapshot with
        {
            Revisions =
            [
                .. snapshot.Revisions.Select(stored => stored.Id == revision.Id
                    ? stored with
                    {
                        Status = DocumentLifecycleStatus.Voided,
                        VoidReason = voided.Reason.ToString(),
                        UpdatedAt = voided.VoidedAt,
                    }
                    : stored),
            ],
        }).Value;
        return DocumentReplayOutcome.Applied;
    }

    /// <summary>Gets whether human review of a revision can begin.</summary>
    /// <param name="revision">The revision.</param>
    /// <returns>Whether the revision is a new draft or was returned for changes.</returns>
    public static bool CanBeginReview(DocumentRevision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        return revision.Status is DocumentLifecycleStatus.DraftGenerated or DocumentLifecycleStatus.ChangesRequested;
    }

    private static Result CheckEdit(DocumentRevision revision, string fieldId, string value)
    {
        if (revision.Content.FindField(fieldId) is not { } field)
        {
            return DocumentErrors.FieldNotFound();
        }

        if (!field.IsEditable)
        {
            return DocumentErrors.FieldIsNotEditable(fieldId);
        }

        return value.Length > DocumentLimits.MaxStaffOverrideLength
            ? DocumentErrors.ValueTooLong("value", DocumentLimits.MaxStaffOverrideLength)
            : Result.Ok();
    }

    private static DocumentManualReviewReasons ClassifyChanges(
        DocumentOrigin replacedOrigin, TravelDocumentRevision replaced, DocumentOrigin origin)
    {
        // WHY: Changes nobody acknowledged on the replaced revision still await a decision.
        var reasons = replaced.RequiresManualReview ? replaced.ManualReviewReasons : DocumentManualReviewReasons.None;
        if (!string.Equals(replacedOrigin.SourceVersion, origin.SourceVersion, StringComparison.Ordinal))
        {
            reasons |= DocumentManualReviewReasons.SourceChanged;
        }

        if (!string.Equals(replacedOrigin.TemplateVersion, origin.TemplateVersion, StringComparison.Ordinal))
        {
            reasons |= DocumentManualReviewReasons.TemplateChanged;
        }

        return reasons;
    }

    // The history proves that the source approved and finalized this exact content, so the replay repeats those decisions.
    private Result SealAgain(DocumentRevision revision, RenderedDocumentArtifact artifact, DocumentOperationContext context)
    {
        if (CanBeginReview(revision))
        {
            _ = Lineage.BeginReview(revision.Id, context);
        }

        if (revision.Status == DocumentLifecycleStatus.InReview)
        {
            var approved = Lineage.Approve(
                revision.Id, revision.Review.Revision, DocumentReviewLanes.Approval, ReviewedReason, revision.Origin, context);
            if (approved.IsFailure)
            {
                return approved;
            }
        }

        return Seal(revision, artifact, revision.Origin, context);
    }

    private Result Seal(
        DocumentRevision revision, RenderedDocumentArtifact artifact, DocumentOrigin currentOrigin, DocumentOperationContext context)
    {
        var content = artifact.Content;
        if (content.Length == 0)
        {
            return DocumentErrors.ArtifactContentRequired();
        }

        if (content.Length > DocumentLimits.MaxFinalizedArtifactBytes)
        {
            return DocumentErrors.ArtifactContentTooLarge();
        }

        var provenance = new DocumentArtifact(
            revision.Id.ToString("N"),
            $"document-{revision.Id:N}-r{revision.Number}.html",
            content.Length,
            DocumentArtifactDigest.ComputeSha256(content),
            ArtifactMediaType,
            artifact.RendererVersion,
            ArtifactRetentionPolicyId);
        var result = Lineage.Seal(revision.Id, revision.Review.Revision, provenance, currentOrigin, context);
        if (result.IsSuccess)
        {
            GetFacts(revision.Id)!.KeepArtifact(content);
        }

        return result;
    }
}
