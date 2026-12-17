using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.DocumentWorkflow;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Stores protected payment instruction snapshots, audit rows and artifacts through the write context.</summary>
/// <param name="context">The Admin write database context.</param>
/// <param name="lineages">Reads the document revisions.</param>
/// <param name="artifacts">Reads the sealed artifact bodies.</param>
/// <param name="protection">Provides the data protectors for snapshots and artifacts.</param>
internal sealed class PaymentInstructionStore(
    AdminWriteDbContext context,
    DocumentWorkflowReader<AdminWriteDbContext> lineages,
    DocumentArtifactReader<AdminWriteDbContext> artifacts,
    PaymentProtection protection) : IPaymentInstructionStore
{
    private const string ReviewAccepted = "Instruction" + nameof(PaymentInstructionAuditOperation.ReviewAccepted);
    private const string ReviewChangesRequested = "Instruction" + nameof(PaymentInstructionAuditOperation.ReviewChangesRequested);

    private IQueryable<DocumentRevisionRecord> InstructionRevisions => lineages.Revisions
        .Where(revision => context.TravelDocuments.Any(
            document => document.Id == revision.LineageId && document.Type == DocumentType.PaymentInstructions));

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
            from revision in InstructionRevisions
            join lineage in lineages.Lineages on revision.LineageId equals lineage.Id
            where revision.Id == documentId
            select new
            {
                revision.Status,
                lineage.Version
            }).SingleOrDefaultAsync(ct);
        return state is null
            ? null
            : (state.Version, state.Status is DocumentLifecycleStatus.Superseded or DocumentLifecycleStatus.Voided);
    }

    /// <inheritdoc />
    public async Task<PaymentInstructionSnapshot?> GetSnapshot(Guid documentId, CancellationToken ct)
    {
        var row = await context.Set<PaymentInstructionRow>().AsNoTracking().SingleOrDefaultAsync(item => item.DocumentId == documentId, ct);
        if (row is null)
        {
            return null;
        }
        var document = await (
            from revision in InstructionRevisions
            join lineage in lineages.Lineages on revision.LineageId equals lineage.Id
            where revision.Id == documentId
            select new
            {
                BookingId = lineage.SourceId,
                revision.Number,
                revision.CreatedAt,
                revision.FinalizedAt
            }).SingleOrDefaultAsync(ct);
        var plaintext = protection.InstructionSnapshots.Unprotect(documentId.ToString("N"), row.ProtectedSnapshot);
        try
        {
            var state = JsonSerializer.Deserialize(plaintext, PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState);
            if (state is null || document is null || state.SchemaVersion != 1 || state.DocumentId != row.DocumentId || state.Revision != row.Revision
                || state.Terms is null || state.Recipient is null || state.Terms.BookingId != row.BookingId || state.Terms.AccountId != row.AccountId
                || state.Terms.AccountRevisionId != row.AccountRevisionId || document.BookingId != row.BookingId || document.Number != row.Revision
                || string.IsNullOrWhiteSpace(state.CreatedBy) || state.CreatedBy.Length > 256
                || !CreatedAtIsConsistent(state, document.CreatedAt))
            {
                throw new CryptographicException("Protected payment instruction state is invalid.");
            }
            var terms = FrozenPaymentInstruction.Restore(state.Terms);
            var recipient = PaymentRecipientDetails.Restore(state.Recipient);
            if (terms.IsFailure || recipient.IsFailure || recipient.Value.SettlementCurrency != terms.Value.SettlementCurrency)
            {
                throw new CryptographicException("Protected payment instruction terms are invalid.");
            }
            return new PaymentInstructionSnapshot(documentId, row.Revision, terms.Value, recipient.Value, state.CreatedBy, state.CreatedAt,
                document.FinalizedAt);
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    /// <summary>
    /// PostgreSQL timestamps retain microseconds, so the document is compared at that precision while the full instant
    /// is preserved and compared inside the protected snapshot.
    /// </summary>
    private static bool CreatedAtIsConsistent(PaymentInstructionSnapshotState state, DateTimeOffset documentCreatedAt) =>
        state.CreatedAt == state.Terms.CreatedAt
        && state.CreatedAt.UtcTicks / 10 == documentCreatedAt.UtcTicks / 10;

    /// <inheritdoc />
    public Task SaveSnapshot(DocumentRevision revision, FrozenPaymentInstruction terms, PaymentAccount account, string actorId, DateTimeOffset now, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var document = context.TravelDocuments.Local.FirstOrDefault(stored => stored.GetFacts(revision.Id) is not null);
        if (document is not { RequiresPaymentInstructionWorkflow: true } || document.BookingId != terms.BookingId || account.Id != terms.AccountId
            || !account.CanDeliver(terms.AccountRevisionId))
        {
            throw new InvalidOperationException("Payment instruction snapshot does not match its approved sources.");
        }
        var state = new PaymentInstructionSnapshotState(1, revision.Id, revision.Number, terms.ExportState(), account.Current.Recipient.ExportState(), actorId, now);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(state, PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState);
        try
        {
            context.Add(new PaymentInstructionRow
            {
                DocumentId = revision.Id,
                BookingId = terms.BookingId,
                AccountId = account.Id,
                AccountRevisionId = terms.AccountRevisionId,
                Revision = revision.Number,
                ProtectedSnapshot = protection.InstructionSnapshots.Protect(revision.Id.ToString("N"), plaintext)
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
    }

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
        var ciphertext = await artifacts.Read(documentId, InstructionRevisions, ct);
        return ciphertext is null ? null : protection.InstructionArtifacts.Unprotect(documentId.ToString("N"), ciphertext);
    }
}
