using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Stores protected payment instruction snapshots, audit rows and artifacts through the write context.</summary>
/// <param name="context">The Admin write database context.</param>
/// <param name="protection">Provides the data protectors for snapshots and artifacts.</param>
internal sealed class PaymentInstructionStore(AdminWriteDbContext context, PaymentProtection protection) : IPaymentInstructionStore
{
    private const string ReviewAccepted = "Instruction" + nameof(PaymentInstructionAuditOperation.ReviewAccepted);
    private const string ReviewChangesRequested = "Instruction" + nameof(PaymentInstructionAuditOperation.ReviewChangesRequested);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDocumentIds(Guid bookingId, CancellationToken ct) => await context.Set<PaymentInstructionRow>().AsNoTracking()
        .Where(row => row.BookingId == bookingId).OrderByDescending(row => row.Revision).Select(row => row.DocumentId).ToArrayAsync(ct);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Guid> Items, PageWindow Window)> GetDocumentIdPage(Guid bookingId, int? page, int pageSize, CancellationToken ct)
    {
        var query = context.Set<PaymentInstructionRow>().AsNoTracking().Where(row => row.BookingId == bookingId);
        var total = await query.CountAsync(ct);
        var window = PageWindow.Create(page, pageSize, total);
        var ids = await query.OrderByDescending(row => row.Revision).ThenBy(row => row.DocumentId)
            .Skip(window.Skip).Take(window.Take).Select(row => row.DocumentId).ToArrayAsync(ct);
        return (ids, window);
    }

    /// <inheritdoc />
    public async Task<(long Version, bool IsRetired)?> GetDocumentState(Guid documentId, CancellationToken ct)
    {
        var state = await (
            from revision in context.DocumentDrafts.AsNoTracking()
            join lineage in context.DocumentLineages.AsNoTracking() on revision.DocumentLineageId equals lineage.Id
            where revision.Id == documentId && revision.Type == DocumentType.PaymentInstructions
            select new
            {
                Revision = revision,
                lineage.Version
            }).SingleOrDefaultAsync(ct);
        return state is null ? null : (state.Version, state.Revision.IsRetired);
    }

    /// <inheritdoc />
    public async Task<PaymentInstructionSnapshot?> GetSnapshot(Guid documentId, CancellationToken ct)
    {
        var row = await context.Set<PaymentInstructionRow>().AsNoTracking().SingleOrDefaultAsync(item => item.DocumentId == documentId, ct);
        if (row is null)
        {
            return null;
        }
        var document = await context.DocumentDrafts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == documentId, ct);
        var plaintext = protection.InstructionSnapshots.Unprotect(documentId.ToString("N"), row.ProtectedSnapshot);
        try
        {
            var state = JsonSerializer.Deserialize(plaintext, PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState);
            if (state is null || document is null || state.SchemaVersion != 1 || state.DocumentId != row.DocumentId || state.Revision != row.Revision
                || state.Terms is null || state.Recipient is null || state.Terms.BookingId != row.BookingId || state.Terms.AccountId != row.AccountId
                || state.Terms.AccountRevisionId != row.AccountRevisionId || document.BookingId != row.BookingId || document.Revision != row.Revision
                || document.Type != DocumentType.PaymentInstructions || string.IsNullOrWhiteSpace(state.CreatedBy) || state.CreatedBy.Length > 256
                || !CreatedAtIsConsistent(state, document))
            {
                throw new CryptographicException("Protected payment instruction state is invalid.");
            }
            var terms = FrozenPaymentInstruction.Restore(state.Terms);
            var recipient = PaymentRecipientDetails.Restore(state.Recipient);
            if (terms.IsFailure || recipient.IsFailure || recipient.Value.SettlementCurrency != terms.Value.Currency)
            {
                throw new CryptographicException("Protected payment instruction terms are invalid.");
            }
            return new PaymentInstructionSnapshot(documentId, row.Revision, terms.Value, recipient.Value, state.CreatedBy, state.CreatedAt,
                document.FinalizedAt is { } finalized ? new DateTimeOffset(finalized, TimeSpan.Zero) : null);
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    /// <summary>
    /// PostgreSQL timestamps retain microseconds, so the document is compared at that precision while the full instant
    /// is preserved and compared inside the protected snapshot.
    /// </summary>
    private static bool CreatedAtIsConsistent(PaymentInstructionSnapshotState state, DocumentDraft document) =>
        state.CreatedAt == state.Terms.CreatedAt
        && state.CreatedAt.UtcTicks / 10 == document.CreatedAt.Ticks / 10;

    /// <inheritdoc />
    public Task SaveSnapshot(DocumentDraft document, FrozenPaymentInstruction terms, PaymentAccount account, string actorId, DateTimeOffset now, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (document.Type != DocumentType.PaymentInstructions || document.BookingId != terms.BookingId || account.Id != terms.AccountId
            || !account.CanDeliver(terms.AccountRevisionId))
        {
            throw new InvalidOperationException("Payment instruction snapshot does not match its approved sources.");
        }
        var state = new PaymentInstructionSnapshotState(1, document.Id, document.Revision, terms.ExportState(), account.Current.Recipient.ExportState(), actorId, now);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(state, PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState);
        try
        {
            context.Add(new PaymentInstructionRow
            {
                DocumentId = document.Id,
                BookingId = terms.BookingId,
                AccountId = account.Id,
                AccountRevisionId = terms.AccountRevisionId,
                Revision = document.Revision,
                ProtectedSnapshot = protection.InstructionSnapshots.Protect(document.Id.ToString("N"), plaintext)
            });
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void AddAudit(Guid bookingId, PaymentInstructionAuditMetadata metadata)
    {
        context.Add(new PaymentAuditRow
        {
            Id = Guid.CreateVersion7(),
            ResourceId = bookingId,
            TargetId = metadata.DocumentId,
            Revision = metadata.Revision,
            ActorId = metadata.ActorId,
            OccurredAt = metadata.OccurredAt,
            Operation = "Instruction" + metadata.Operation,
            Reason = metadata.Reason.ToString(),
            SelfApproved = metadata.SelfApproved,
            ActiveStaffCount = metadata.ActiveStaffCount
        });
        if (metadata.Operation is PaymentInstructionAuditOperation.ReviewAccepted or PaymentInstructionAuditOperation.ReviewChangesRequested)
        {
            FindLineage(metadata.DocumentId).MarkRecordChanged();
        }
    }

    // A review decides about the document, but the other audit rows do not change it, so no foreign key declares the row as its part.
    private EntityEntry<DocumentLineage> FindLineage(Guid documentId) =>
        context.DocumentDrafts.Local.FindEntry(documentId) is { Entity.DocumentLineageId: var lineageId }
        && context.DocumentLineages.Local.FindEntry(lineageId) is { } lineage
            ? lineage
            : throw new InvalidOperationException($"A review needs the reviewed document {documentId} loaded in the same context.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<PaymentInstructionAuditMetadata>> GetAudits(Guid documentId, CancellationToken ct)
    {
        var rows = await context.Set<PaymentAuditRow>().AsNoTracking().Where(row => row.TargetId == documentId && row.Operation.StartsWith("Instruction"))
            .OrderBy(row => row.Sequence).ToArrayAsync(ct);
        return [.. rows.Select(row => ToAudit(documentId, row))];
    }

    /// <inheritdoc />
    public async Task<PaymentInstructionAuditMetadata?> GetLatestAudit(Guid documentId, IReadOnlyList<PaymentInstructionAuditOperation> operations, CancellationToken ct)
    {
        var names = operations.Select(static operation => "Instruction" + operation).ToArray();
        var row = await context.Set<PaymentAuditRow>().AsNoTracking()
            .Where(row => row.TargetId == documentId && names.Contains(row.Operation))
            .OrderByDescending(row => row.Sequence).FirstOrDefaultAsync(ct);
        return row is null ? null : ToAudit(documentId, row);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<PaymentInstructionAuditMetadata> Items, PageWindow Window)?> GetReviewPage(Guid documentId, int? page, int pageSize, CancellationToken ct)
    {
        if (!await context.Set<PaymentInstructionRow>().AnyAsync(row => row.DocumentId == documentId, ct))
        {
            return null;
        }

        var query = context.Set<PaymentAuditRow>().AsNoTracking()
            .Where(row => row.TargetId == documentId && (row.Operation == ReviewAccepted || row.Operation == ReviewChangesRequested));
        var total = await query.CountAsync(ct);
        var window = PageWindow.Create(page, pageSize, total);
        var rows = await query.OrderBy(row => row.Sequence).Skip(window.Skip).Take(window.Take).ToArrayAsync(ct);
        return (rows.Select(row => ToAudit(documentId, row)).ToArray(), window);
    }

    private static PaymentInstructionAuditMetadata ToAudit(Guid documentId, PaymentAuditRow row) => new(documentId, checked((int)row.Revision), row.ActorId, row.OccurredAt,
        Enum.Parse<PaymentInstructionAuditOperation>(row.Operation["Instruction".Length..]), Enum.Parse<FinancialReason>(row.Reason), row.SelfApproved, row.ActiveStaffCount);

    /// <inheritdoc />
    public byte[] ProtectArtifact(Guid documentId, byte[] artifact) => protection.InstructionArtifacts.Protect(documentId.ToString("N"), artifact);

    /// <inheritdoc />
    public async Task<byte[]?> GetArtifact(Guid documentId, CancellationToken ct)
    {
        var ciphertext = await DocumentStore.ReadVerifiedArtifactContent(
            context, documentId, context.DocumentDrafts.Where(draft => draft.Type == DocumentType.PaymentInstructions), ct);
        return ciphertext is null ? null : protection.InstructionArtifacts.Unprotect(documentId.ToString("N"), ciphertext);
    }
}
