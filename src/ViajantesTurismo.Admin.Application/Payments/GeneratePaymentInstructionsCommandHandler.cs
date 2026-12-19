using SharedKernel.DocumentWorkflow;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Generates protected financial snapshots through existing document lineage, branding and draft retention.</summary>
public sealed class GeneratePaymentInstructionsCommandHandler(PaymentCommandIdempotency executor, ITourStore tours, IPaymentAccountStore accounts,
    IDocumentStore documents, IPaymentInstructionStore instructions, DocumentBrandingSource branding, TimeProvider clock) : ICommandHandler<GeneratePaymentInstructionsCommand, Result<Guid>>
{
    /// <summary>Creates an immutable draft; no generated financial field is staff-editable.</summary>
    public async ValueTask<Result<Guid>> Handle(GeneratePaymentInstructionsCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Input.InstallmentIds is null)
        {
            return FinancialErrors.Invalid("installments").ConvertError<Guid>();
        }
        var input = command.Input with
        {
            InstallmentIds = [.. command.Input.InstallmentIds.Order()]
        };
        var fingerprint = PaymentCommandFingerprint.Create(command.BookingId, command.ReplacesDocumentId, command.ActorId, input, PaymentFinancialContractJsonContext.Default.GeneratePaymentInstructionsDto);
        return await executor.Execute(command.OperationScope, command.IdempotencyKey, fingerprint, async () =>
        {
            var tour = await tours.GetByBookingId(command.BookingId, ct);
            var booking = tour?.Bookings.SingleOrDefault(item => item.Id == command.BookingId);
            var account = await accounts.GetById(input.AccountId, ct);
            if (tour is null || booking is null || account is null)
            {
                return Result.NotFound(detail: "Payment instruction source not found.").ConvertError<Guid>();
            }
            if (booking.FinancialHistory?.Version != input.ExpectedVersion || account.Version != input.ExpectedAccountVersion)
            {
                return FinancialErrors.Changed().ConvertError<Guid>();
            }
            var capturedBranding = await branding.Capture(ct);
            if (capturedBranding.IsFailure)
            {
                return capturedBranding.ConvertError<CapturedBranding, Guid>();
            }
            var now = clock.GetUtcNow();
            var audit = DocumentAuditContext.Create(command.ActorId, Guid.CreateVersion7().ToString("N"));
            if (audit.IsFailure)
            {
                return audit.ConvertError<DocumentAuditContext, Guid>();
            }
            var frozen = tour.CreateBookingPaymentInstruction(command.BookingId, account, input.InstallmentIds, input.QuoteId, "VT-" + Guid.CreateVersion7().ToString("N"), now);
            if (frozen.IsFailure)
            {
                return frozen.ConvertError<FrozenPaymentInstruction, Guid>();
            }
            var draft = PaymentInstructionContentFactory.Create(frozen.Value, capturedBranding.Value, tour.GetBookingTravelerCustomerIds(command.BookingId));
            // WHY: The instructions rely on the terms and the recipient read above, so storing the document refuses a newer booking or account.
            tours.RequireUnchanged(booking);
            accounts.RequireUnchanged(account);
            var stored = await StoreDocument(command, input.ExpectedDocumentVersion, draft, now, audit.Value, ct);
            if (stored.IsFailure)
            {
                return stored.ConvertError<DocumentRevision, Guid>();
            }
            var revision = stored.Value;
            await instructions.SaveSnapshot(revision, frozen.Value, account, command.ActorId, now, ct);
            instructions.AddAudit(command.BookingId, new PaymentInstructionAuditMetadata(revision.Id, revision.Number, command.ActorId, now,
                PaymentInstructionAuditOperation.Generated, FinancialReason.InstructionGenerated, false));
            return Result.Ok(revision.Id);
        }, ct);
    }

    private async Task<Result<DocumentRevision>> StoreDocument(
        GeneratePaymentInstructionsCommand command,
        long? expectedVersion,
        TravelDocumentDraft draft,
        DateTimeOffset now,
        DocumentAuditContext audit,
        CancellationToken ct)
    {
        if (command.ReplacesDocumentId is { } previousId)
        {
            var document = await documents.GetByDocumentId(previousId, ct);
            if (document is null || document.BookingId != command.BookingId || !document.RequiresPaymentInstructionWorkflow)
            {
                return Result.NotFound(detail: "Payment instruction lineage not found.").ConvertError<DocumentRevision>();
            }
            if (expectedVersion != document.Version)
            {
                return FinancialErrors.Changed().ConvertError<DocumentRevision>();
            }
            var regenerated = document.Regenerate(previousId, draft, now, audit);
            if (regenerated.IsSuccess)
            {
                await documents.Save(document, ct);
            }
            return regenerated;
        }
        if ((await instructions.GetDocumentIds(command.BookingId, ct)).Count > 0)
        {
            return Result.Conflict(detail: "Payment instructions already exist. Explicitly regenerate the current revision.").ConvertError<DocumentRevision>();
        }
        if (expectedVersion is not null)
        {
            return FinancialErrors.Invalid("documentVersion").ConvertError<DocumentRevision>();
        }
        var created = TravelDocument.Create(Guid.CreateVersion7(), DocumentType.PaymentInstructions, DocumentAudience.Customer, draft, now, audit);
        if (created.IsFailure)
        {
            return created.ConvertError<TravelDocument, DocumentRevision>();
        }
        await documents.Save(created.Value, ct);
        return Result.Ok(created.Value.Lineage.Revisions.Single());
    }
}
