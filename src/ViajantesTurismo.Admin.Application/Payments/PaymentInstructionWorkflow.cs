using System.Security.Cryptography;
using SharedKernel.Idempotency;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Coordinates revision-preconditioned instruction approval, protected finalization and revalidated authenticated delivery.</summary>
public sealed class PaymentInstructionWorkflow(ISender sender, PaymentCommandIdempotency commands, IPaymentInstructionStore instructions,
    IPaymentAccountStore accounts, IDocumentStore documents, IDocumentQueryService queries, ITourStore tours, IUnitOfWork unitOfWork, TimeProvider clock, StaffingReader staffing, IDocumentDispositionHistoryStore history)
{
    /// <summary>Applies an explicit confirmed lifecycle action; independent review uses a separate operation.</summary>
    /// <remarks>Finalization rechecks eligibility after all preparation, so no expired quote or retired recipient may be finalized.</remarks>
    public async ValueTask<Result<Guid>> Change(Guid documentId, UpdatePaymentInstructionsDto input, string actorId, IdempotencyKey key, PaymentInstructionAuditOperation operation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!Confirmed(input, operation))
        {
            return FinancialErrors.Invalid("confirmation").ConvertError<Guid>();
        }
        var initial = await instructions.GetSnapshot(documentId, ct);
        if (initial is null)
        {
            return Result.NotFound(detail: "Payment instruction not found.").ConvertError<Guid>();
        }
        var target = TargetOf(initial);
        ICommand<Result<Guid>> command = operation switch
        {
            PaymentInstructionAuditOperation.Approved => new ApprovePaymentInstructionsCommand(target, input, actorId, key),
            PaymentInstructionAuditOperation.Finalized => new FinalizePaymentInstructionsCommand(target, input, actorId, key),
            PaymentInstructionAuditOperation.ApprovalWithdrawn => new WithdrawPaymentInstructionApprovalCommand(target, input, actorId, key),
            PaymentInstructionAuditOperation.Voided => new VoidPaymentInstructionsCommand(target, input, actorId, key),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        return await sender.Send(command, ct);
    }

    /// <summary>Applies the validated lifecycle operation inside the command's transaction.</summary>
    internal async ValueTask<Result<Guid>> ApplyChange(PaymentInstructionTarget target, string scope, UpdatePaymentInstructionsDto input,
        string actorId, IdempotencyKey key, PaymentInstructionAuditOperation operation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!Confirmed(input, operation))
        {
            return FinancialErrors.Invalid("confirmation").ConvertError<Guid>();
        }
        var documentId = target.DocumentId;
        var fingerprint = PaymentCommandFingerprint.Create(target.BookingId, documentId, actorId, input, PaymentFinancialContractJsonContext.Default.UpdatePaymentInstructionsDto);
        return await commands.Execute(scope, key, fingerprint, async () =>
        {
            var tour = await tours.GetByBookingId(target.BookingId, ct);
            var loaded = await Load(target, ct);
            if (loaded.IsFailure)
            {
                return loaded.ConvertError<PaymentInstructionSources, Guid>();
            }
            var current = loaded.Value;
            if (current.Document.Version != input.ExpectedDocumentVersion)
            {
                return FinancialErrors.Changed().ConvertError<Guid>();
            }
            var reliesOnSources = operation is PaymentInstructionAuditOperation.Approved or PaymentInstructionAuditOperation.Finalized;
            var account = reliesOnSources ? await FindEligibleAccount(current.Snapshot, tour, ct) : null;
            if (reliesOnSources && account is null)
            {
                return FinancialErrors.Changed().ConvertError<Guid>();
            }
            var now = clock.GetUtcNow();
            var audit = DocumentAuditContext.Create(actorId, Guid.CreateVersion7().ToString("N"));
            if (audit.IsFailure)
            {
                return audit.ConvertError<DocumentAuditContext, Guid>();
            }
            int? activeStaffCount = null;
            var wasFinalized = current.Revision.IsFinalized;
            Result result;
            switch (operation)
            {
                case PaymentInstructionAuditOperation.Approved:
                    var prepared = await PrepareApproval(current, documentId, actorId, audit.Value, now, ct);
                    if (prepared.IsFailure)
                    {
                        return prepared.ConvertError<int, Guid>();
                    }
                    activeStaffCount = prepared.Value;
                    result = current.Document.Approve(documentId, current.Revision.Origin, now, audit.Value);
                    break;
                case PaymentInstructionAuditOperation.Finalized:
                    var approvalDecision = await instructions.GetLatestAudit(documentId,
                        [PaymentInstructionAuditOperation.Approved, PaymentInstructionAuditOperation.ApprovalWithdrawn], ct);
                    if (approvalDecision?.Operation != PaymentInstructionAuditOperation.Approved)
                    {
                        return FinancialErrors.Unavailable().ConvertError<Guid>();
                    }
                    if (!await Eligible(current, tour, ct))
                    {
                        return FinancialErrors.Changed().ConvertError<Guid>();
                    }
                    now = clock.GetUtcNow();
                    result = FinalizeWithProtectedArtifact(current, now, audit.Value);
                    break;
                case PaymentInstructionAuditOperation.ApprovalWithdrawn:
                    result = current.Document.WithdrawApproval(documentId, now, audit.Value);
                    break;
                case PaymentInstructionAuditOperation.Voided:
                    result = current.Document.Void(documentId, DocumentVoidReason.AdministrativeVoid, now, audit.Value);
                    break;
                default:
                    return FinancialErrors.Invalid("operation").ConvertError<Guid>();
            }
            if (result.IsFailure)
            {
                return result.ConvertError<Guid>();
            }
            if (operation == PaymentInstructionAuditOperation.Finalized && !await Eligible(current, tour, ct))
            {
                return FinancialErrors.Changed().ConvertError<Guid>();
            }
            if (operation == PaymentInstructionAuditOperation.Finalized)
            {
                history.Add(DocumentDispositionHistoryRecords.Finalized(current.Document, documentId));
            }
            if (wasFinalized && operation is PaymentInstructionAuditOperation.Voided or PaymentInstructionAuditOperation.ApprovalWithdrawn)
            {
                // Withdrawing the approval of a finalized revision voids it, so both operations record the void.
                history.Add(DocumentDispositionHistoryRecords.Voided(current.Document, documentId));
            }
            instructions.AddAudit(target.BookingId, new PaymentInstructionAuditMetadata(documentId, current.Revision.Number, actorId, now,
                operation, FinancialMappings.Map(input.Reason), operation == PaymentInstructionAuditOperation.Approved && actorId == current.Snapshot.CreatedBy, activeStaffCount));
            if (tour is not null && account is not null)
            {
                // An approval and a finalization rely on the terms and the recipient they read, so the save refuses a newer booking or account.
                tours.RequireUnchanged(tour.Bookings.Single(booking => booking.Id == current.Snapshot.Terms.BookingId));
                accounts.RequireUnchanged(account);
            }
            await documents.Save(current.Document, ct);
            return Result.Ok(documentId);
        }, ct);
    }

    /// <summary>
    /// Checks the independent review rule, starts the review and acknowledges the pending changes of a regenerated revision, so the
    /// confirmed approval is the acknowledgement that the acknowledgement route refuses for payment instructions.
    /// </summary>
    private async ValueTask<Result<int>> PrepareApproval(PaymentInstructionSources current, Guid documentId, string actorId,
        DocumentAuditContext audit, DateTimeOffset now, CancellationToken ct)
    {
        var activeStaff = await staffing.ForDecision(actorId, ct);
        var latestReview = await instructions.GetLatestAudit(documentId,
            [PaymentInstructionAuditOperation.ReviewAccepted, PaymentInstructionAuditOperation.ReviewChangesRequested], ct);
        var acceptedReviewer = latestReview is { Operation: PaymentInstructionAuditOperation.ReviewAccepted } review && review.Revision == current.Revision.Number
            ? review.ActorId : null;
        if (!IndependentReview.IsSatisfied(activeStaff, current.Snapshot.CreatedBy, actorId, acceptedReviewer, current.Snapshot.CreatedAt))
        {
            return FinancialErrors.IndependentReviewRequired().ConvertError<int>();
        }
        if (TravelDocument.CanBeginReview(current.Revision))
        {
            var begun = current.Document.Lineage.BeginReview(documentId, audit.At(now));
            if (begun.IsFailure)
            {
                return begun.ConvertError<int>();
            }
        }
        if (current.Document.GetFacts(documentId) is { RequiresManualReview: true })
        {
            var acknowledged = current.Document.AcknowledgeChanges(documentId, audit);
            if (acknowledged.IsFailure)
            {
                return acknowledged.ConvertError<int>();
            }
        }
        return Result.Ok(activeStaff.Count);
    }

    /// <summary>Records an independent review, which a different active member must accept before approval while two or more staff are active.</summary>
    public async ValueTask<Result<Guid>> Review(Guid documentId, ReviewPaymentInstructionsDto input, string actorId, IdempotencyKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var initial = await instructions.GetSnapshot(documentId, ct);
        if (initial is null)
        {
            return Result.NotFound(detail: "Payment instruction not found.").ConvertError<Guid>();
        }
        return await sender.Send(new ReviewPaymentInstructionsCommand(TargetOf(initial), input, actorId, key), ct);
    }

    /// <summary>Applies an independent review inside the command's transaction.</summary>
    internal async ValueTask<Result<Guid>> ApplyReview(PaymentInstructionTarget target, string scope, ReviewPaymentInstructionsDto input,
        string actorId, IdempotencyKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var documentId = target.DocumentId;
        var fingerprint = PaymentCommandFingerprint.Create(target.BookingId, documentId, actorId, input, PaymentFinancialContractJsonContext.Default.ReviewPaymentInstructionsDto);
        return await commands.Execute(scope, key, fingerprint, async () =>
        {
            var loaded = await Load(target, ct);
            if (loaded.IsFailure)
            {
                return loaded.ConvertError<PaymentInstructionSources, Guid>();
            }
            var current = loaded.Value;
            if (current.Document.Version != input.ExpectedDocumentVersion)
            {
                return FinancialErrors.Changed().ConvertError<Guid>();
            }
            var decision = FinancialReviewDecision.Create(documentId, current.Revision.Number, current.Snapshot.CreatedBy, actorId, clock.GetUtcNow(), input.ChangesRequested);
            if (decision.IsFailure)
            {
                return decision.ConvertError<FinancialReviewDecision, Guid>();
            }
            instructions.AddAudit(target.BookingId, new PaymentInstructionAuditMetadata(documentId, current.Revision.Number, actorId, decision.Value.ReviewedAt,
                input.ChangesRequested ? PaymentInstructionAuditOperation.ReviewChangesRequested : PaymentInstructionAuditOperation.ReviewAccepted,
                input.ChangesRequested ? FinancialReason.ReviewChangesRequested : FinancialReason.ReviewAccepted, false));
            // Saving the document advances its version, so an approval that has not seen this review is refused.
            await documents.Save(current.Document, ct);
            return Result.Ok(documentId);
        }, ct);
    }

    /// <summary>Rechecks eligibility before and after its audit is saved, then releases a protected artifact through the existing download proxy.</summary>
    public async Task<Result<FinalizedDocumentArtifact>> Download(Guid documentId, string? actorId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return FinancialErrors.Invalid("actor").ConvertError<FinalizedDocumentArtifact>();
        }
        var initial = await instructions.GetSnapshot(documentId, ct);
        if (initial is null)
        {
            return Result.NotFound(detail: "Payment instruction not found.").ConvertError<FinalizedDocumentArtifact>();
        }
        return await sender.Send(new DownloadPaymentInstructionsCommand(TargetOf(initial), actorId), ct);
    }

    /// <summary>Stages the authenticated download audit and revalidates artifact release.</summary>
    internal async ValueTask<Result<FinalizedDocumentArtifact>> ReadArtifact(PaymentInstructionTarget target, string actorId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return FinancialErrors.Invalid("actor").ConvertError<FinalizedDocumentArtifact>();
        }
        var tour = await tours.GetByBookingId(target.BookingId, ct);
        var loaded = await Load(target, ct);
        if (loaded.IsFailure)
        {
            return loaded.ConvertError<PaymentInstructionSources, FinalizedDocumentArtifact>();
        }
        var current = loaded.Value;
        if (current.Revision is not { IsFinalized: true, Artifact: { } artifact } || !await Eligible(current, tour, ct))
        {
            return FinancialErrors.Changed().ConvertError<FinalizedDocumentArtifact>();
        }
        var bytes = await instructions.GetArtifact(target.DocumentId, ct);
        if (bytes is null)
        {
            return FinancialErrors.Unavailable().ConvertError<FinalizedDocumentArtifact>();
        }
        var release = false;
        try
        {
            instructions.AddAudit(target.BookingId, new PaymentInstructionAuditMetadata(target.DocumentId, target.Revision, actorId, clock.GetUtcNow(),
                PaymentInstructionAuditOperation.Downloaded, FinancialReason.InstructionDownloaded, false));
            await unitOfWork.SaveEntities(ct);
            if (!await Eligible(current, tour, ct))
            {
                return FinancialErrors.Changed().ConvertError<FinalizedDocumentArtifact>();
            }
            release = true;
            return Result.Ok(new FinalizedDocumentArtifact(target.DocumentId, target.BookingId, target.Revision, bytes, artifact.Name));
        }
        finally
        {
            if (!release)
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }
    }

    /// <summary>Lists one page of retained booking instruction revisions with their latest review, without exposing recipient details.</summary>
    public async Task<GetPaymentInstructionPageDto> ListPageForBooking(Guid bookingId, int? page, int pageSize, CancellationToken ct)
    {
        var (ids, window) = await instructions.GetDocumentIdPage(bookingId, page, pageSize, ct);
        return new GetPaymentInstructionPageDto
        {
            Items = await ProjectRevisions(ids, ct),
            Page = window.Page,
            PageSize = window.PageSize,
            Total = window.Total
        };
    }

    /// <summary>Lists one page of independent reviews for the specified instruction revision.</summary>
    public async Task<GetPaymentInstructionReviewPageDto?> GetReviewPage(Guid documentId, int? page, int pageSize, CancellationToken ct)
    {
        var reviews = await instructions.GetReviewPage(documentId, page, pageSize, ct);
        return reviews is { } result ? new GetPaymentInstructionReviewPageDto
        {
            Items = [.. result.Items.Select(ProjectReview)],
            Page = result.Window.Page,
            PageSize = result.Window.PageSize,
            Total = result.Window.Total
        } : null;
    }

    private async Task<IReadOnlyList<GetPaymentInstructionDto>> ProjectRevisions(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var results = new List<GetPaymentInstructionDto>(ids.Count);
        foreach (var document in await queries.GetByIds(ids, ct))
        {
            if (await ReadInstruction(document.Id, ct) is { } instruction)
            {
                results.Add(await Project(document, instruction, ct));
            }
        }
        return results;
    }

    /// <summary>Projects generated financial fields, masked recipient metadata and the latest independent review for Admin confirmation.</summary>
    /// <remarks>The full review history of a revision is read one page at a time through <see cref="GetReviewPage"/>.</remarks>
    public async Task<GetPaymentInstructionDto?> GetById(Guid documentId, CancellationToken ct) =>
        await ReadInstruction(documentId, ct) is { } instruction && await queries.GetById(documentId, ct) is { } document
            ? await Project(document, instruction, ct)
            : null;

    private async Task<(long Version, bool IsRetired, PaymentInstructionSnapshot Snapshot)?> ReadInstruction(Guid documentId, CancellationToken ct)
    {
        var state = await instructions.GetDocumentState(documentId, ct);
        var snapshot = await instructions.GetSnapshot(documentId, ct);
        return state is { } current && snapshot is not null ? (current.Version, current.IsRetired, snapshot) : null;
    }

    private async Task<GetPaymentInstructionDto> Project(
        GetDocumentDto document, (long Version, bool IsRetired, PaymentInstructionSnapshot Snapshot) instruction, CancellationToken ct)
    {
        var documentId = document.Id;
        var snapshot = instruction.Snapshot;
        var approval = await instructions.GetLatestAudit(documentId, [PaymentInstructionAuditOperation.Approved], ct);
        var review = await instructions.GetLatestAudit(documentId,
            [PaymentInstructionAuditOperation.ReviewAccepted, PaymentInstructionAuditOperation.ReviewChangesRequested], ct);
        return new GetPaymentInstructionDto
        {
            Document = document,
            DocumentVersion = instruction.Version,
            AccountId = snapshot.Terms.AccountId,
            AccountRevisionId = snapshot.Terms.AccountRevisionId,
            MaskedRecipient = snapshot.Recipient.MaskedIdentifier,
            Eligible = !instruction.IsRetired && await Eligible(snapshot, await tours.GetByBookingId(snapshot.Terms.BookingId, ct), ct),
            ObligationCurrency = snapshot.Terms.ObligationCurrency.Code,
            ObligationAmount = snapshot.Terms.ObligationAmount,
            SettlementAmount = snapshot.Terms.SettlementAmount,
            SettlementCurrency = snapshot.Terms.SettlementCurrency.Code,
            PaymentReference = snapshot.Terms.Reference,
            QuoteExpiresAt = snapshot.Terms.QuoteExpiresAt,
            Approval = new FinancialApprovalDto
            {
                CreatedBy = snapshot.CreatedBy,
                CreatedAt = snapshot.CreatedAt,
                ApprovedBy = approval?.ActorId,
                ApprovedAt = approval?.OccurredAt,
                ApprovalReason = approval is null ? null : FinancialReasonDto.InstructionApproved,
                SelfApproved = approval?.SelfApproved ?? false,
                ActiveStaffCount = approval?.ActiveStaffCount
            },
            Reviews = review is null ? [] : [ProjectReview(review)]
        };
    }

    private static GetFinancialReviewDto ProjectReview(PaymentInstructionAuditMetadata review) => new()
    {
        TargetId = review.DocumentId,
        TargetRevision = review.Revision,
        ReviewerId = review.ActorId,
        ReviewedAt = review.OccurredAt,
        ChangesRequested = review.Operation == PaymentInstructionAuditOperation.ReviewChangesRequested
    };

    private Result FinalizeWithProtectedArtifact(PaymentInstructionSources current, DateTimeOffset now, DocumentAuditContext audit)
    {
        var documentId = current.Revision.Id;
        var plaintext = PaymentInstructionArtifactRenderer.Render(current.Revision.Content, current.Snapshot);
        try
        {
            return current.Document.Finalize(
                documentId,
                new RenderedDocumentArtifact(instructions.ProtectArtifact(documentId, plaintext), DocumentArtifactRendererVersion.Current),
                current.Revision.Origin,
                now,
                audit);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private async Task<Result<PaymentInstructionSources>> Load(Guid documentId, CancellationToken ct)
    {
        var document = await documents.GetByDocumentId(documentId, ct);
        var snapshot = await instructions.GetSnapshot(documentId, ct);
        return document is { RequiresPaymentInstructionWorkflow: true } && document.Lineage.GetRevision(documentId) is { } revision && snapshot is not null
            ? Result.Ok(new PaymentInstructionSources(document, revision, snapshot)) : Result.NotFound(detail: "Payment instruction not found.").ConvertError<PaymentInstructionSources>();
    }
    private async Task<Result<PaymentInstructionSources>> Load(PaymentInstructionTarget target, CancellationToken ct)
    {
        var loaded = await Load(target.DocumentId, ct);
        return loaded.IsSuccess && TargetOf(loaded.Value.Snapshot) != target
            ? FinancialErrors.Changed().ConvertError<PaymentInstructionSources>()
            : loaded;
    }

    private async Task<bool> Eligible(PaymentInstructionSources current, Tour? tour, CancellationToken ct) =>
        await Eligible(current.Snapshot, tour, ct);

    private async Task<bool> Eligible(PaymentInstructionSnapshot snapshot, Tour? tour, CancellationToken ct) =>
        await FindEligibleAccount(snapshot, tour, ct) is not null;

    private async Task<PaymentAccount?> FindEligibleAccount(PaymentInstructionSnapshot snapshot, Tour? tour, CancellationToken ct)
    {
        var account = await accounts.GetById(snapshot.Terms.AccountId, ct);
        return tour is not null && account is not null && tour.CanDeliverBookingPaymentInstruction(snapshot.Terms, account, clock.GetUtcNow())
            ? account
            : null;
    }

    private static PaymentInstructionTarget TargetOf(PaymentInstructionSnapshot snapshot) =>
        new(snapshot.DocumentId, snapshot.Terms.BookingId, snapshot.Terms.AccountId, snapshot.Revision);

    private static bool Confirmed(UpdatePaymentInstructionsDto input, PaymentInstructionAuditOperation operation)
    {
        var expectedReason = operation switch
        {
            PaymentInstructionAuditOperation.Approved => FinancialReasonDto.InstructionApproved,
            PaymentInstructionAuditOperation.Finalized => FinancialReasonDto.InstructionFinalized,
            PaymentInstructionAuditOperation.ApprovalWithdrawn => FinancialReasonDto.ApprovalWithdrawn,
            PaymentInstructionAuditOperation.Voided => FinancialReasonDto.InstructionVoided,
            _ => FinancialReasonDto.None
        };
        return input.Confirmed && input.Reason == expectedReason && expectedReason != FinancialReasonDto.None;
    }
}
