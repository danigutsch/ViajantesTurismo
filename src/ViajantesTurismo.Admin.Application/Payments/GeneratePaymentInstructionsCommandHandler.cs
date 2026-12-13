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
                return capturedBranding.ConvertError<DocumentBrandingSnapshotValues, Guid>();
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
            tours.RequireUnchanged(booking);
            accounts.RequireUnchanged(account);
            var content = PaymentInstructionContentFactory.Create(frozen.Value, capturedBranding.Value, tour.GetBookingTravelerCustomerIds(command.BookingId));
            if (content.IsFailure)
            {
                return content.ConvertError<DocumentDraftContent, Guid>();
            }
            var stored = await StoreDocument(command, input.ExpectedDocumentVersion, content.Value, now, audit.Value, ct);
            if (stored.IsFailure)
            {
                return stored.ConvertError<DocumentDraft, Guid>();
            }
            var document = stored.Value;
            await instructions.SaveSnapshot(document, frozen.Value, account, command.ActorId, now, ct);
            instructions.AddAudit(command.BookingId, new PaymentInstructionAuditMetadata(document.Id, document.Revision, command.ActorId, now,
                PaymentInstructionAuditOperation.Generated, FinancialReason.InstructionGenerated, false));
            return Result.Ok(document.Id);
        }, ct);
    }

    private async Task<Result<DocumentDraft>> StoreDocument(
        GeneratePaymentInstructionsCommand command,
        long? expectedVersion,
        DocumentDraftContent content,
        DateTimeOffset now,
        DocumentAuditContext audit,
        CancellationToken ct)
    {
        if (command.ReplacesDocumentId is { } previousId)
        {
            var lineage = await documents.GetByDocumentId(previousId, ct);
            if (lineage is null || lineage.BookingId != command.BookingId || !lineage.RequiresPaymentInstructionWorkflow)
            {
                return Result.NotFound(detail: "Payment instruction lineage not found.").ConvertError<DocumentDraft>();
            }
            return expectedVersion == lineage.Version
                ? lineage.CreateRevision(previousId, content, now.UtcDateTime, audit)
                : FinancialErrors.Changed().ConvertError<DocumentDraft>();
        }
        if ((await instructions.GetDocumentIds(command.BookingId, ct)).Count > 0)
        {
            return Result.Conflict(detail: "Payment instructions already exist. Explicitly regenerate the current revision.").ConvertError<DocumentDraft>();
        }
        if (expectedVersion is not null)
        {
            return FinancialErrors.Invalid("documentVersion").ConvertError<DocumentDraft>();
        }
        var created = DocumentLineage.Create(Guid.CreateVersion7(), command.BookingId, DocumentType.PaymentInstructions, DocumentAudience.Customer, content, now.UtcDateTime, audit);
        if (created.IsFailure)
        {
            return created.ConvertError<DocumentLineage, DocumentDraft>();
        }
        documents.Add(created.Value);
        return Result.Ok(created.Value.Revisions.Single());
    }
}
