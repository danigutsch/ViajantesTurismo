using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Mediator.EntityFrameworkCore;
using SharedKernel.AuditTrail;
using SharedKernel.Results;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Api.Operations;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Documents;

/// <summary>Composes the real hold store, guard, transaction and purge handlers over a migrated PostgreSQL database.</summary>
internal sealed class DocumentHoldPostgreSqlHarness : IAsyncDisposable
{
    private static readonly JsonSerializerOptions ExportFileOptions = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = AppJsonSerializerContext.Default,
    };

    private static readonly DocumentDispositionHistoryKeyRing ExportKeyRing = DocumentDispositionHistoryKeyRing.Create(
        DocumentDispositionHistorySigningKey.Create("hosted-test", "hosted-test-only-disposition-history-key"u8).Value, []).Value;

    private readonly ServiceProvider provider;
    private readonly RecordingLogger<AdminTransactionBehavior<ReleaseDocumentHoldCommand, Result<Hold>>> releaseLogger = new();

    private DocumentHoldPostgreSqlHarness(ServiceProvider provider)
    {
        this.provider = provider;
    }

    /// <summary>Creates the harness over the given database; the schema must already be migrated. Retry must be off to hold a transaction open. A given failure replaces the real hold guard with one that always throws it. A given clock replaces the system clock.</summary>
    public static DocumentHoldPostgreSqlHarness Create(
        string connectionString, bool enableRetryOnFailure = true, Exception? holdGuardFailure = null, TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(timeProvider ?? TimeProvider.System);
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        if (holdGuardFailure is not null)
        {
            services.AddSingleton<IDispositionHoldGuard>(new FakeDispositionHoldGuard { Failure = holdGuardFailure });
        }

        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>(options => options.UseNpgsql(connectionString, npgsql =>
        {
            if (enableRetryOnFailure)
            {
                npgsql.EnableRetryOnFailure();
            }
        }));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AdminWriteDbContext>());
        services.AddScoped<IDocumentStore, DocumentStore>();
        services.AddScoped<IDocumentAuditStore, DocumentAuditStore>();
        services.AddScoped<IDocumentIdempotencyRetentionStore, DocumentIdempotencyRetentionStore>();
        services.AddScoped<IDocumentHoldQuery, DocumentHoldQuery>();
        services.AddScoped<IReadCommittedTransaction>(sp => sp.GetRequiredService<AdminWriteDbContext>());
        services.AddScoped<DocumentHoldGate>();
        services.AddScoped<DocumentAuditWriter>();
        services.AddScoped<PlaceDocumentHoldCommandHandler>();
        services.AddScoped<IAfterRollback<PlaceDocumentHoldCommand, Result<Hold>>, DocumentRejectionRollbackAudit<PlaceDocumentHoldCommand, Result<Hold>>>();
        services.AddScoped<ReleaseDocumentHoldCommandHandler>();
        services.AddScoped<StaffingReader>();
        services.AddScoped<IStaffDirectoryStore, StaffDirectoryStore>();
        services.AddSingleton<IAuditTrailSink<StaffDirectoryAuditRecord>, StaffDirectoryAuditTrailSink>();
        services.AddSingleton<IAuditTrailSink<SubjectRequestAuditRecord>, SubjectRequestAuditTrailSink>();
        services.AddScoped<IDocumentHoldReleaseStore, DocumentHoldReleaseStore>();
        services.AddScoped<IAfterRollback<ReleaseDocumentHoldCommand, Result<Hold>>, DocumentRejectionRollbackAudit<ReleaseDocumentHoldCommand, Result<Hold>>>();
        services.AddScoped<ApproveDocumentHoldReleaseCommandHandler>();
        services.AddScoped<IAfterRollback<ApproveDocumentHoldReleaseCommand, Result<Hold>>, DocumentRejectionRollbackAudit<ApproveDocumentHoldReleaseCommand, Result<Hold>>>();
        services.AddScoped<WithdrawDocumentHoldReleaseCommandHandler>();
        services.AddScoped<IAfterRollback<WithdrawDocumentHoldReleaseCommand, Result<Hold>>, DocumentRejectionRollbackAudit<WithdrawDocumentHoldReleaseCommand, Result<Hold>>>();
        services.AddScoped<ListDocumentHoldsQueryHandler>();
        services.AddScoped<GetDocumentHoldQueryHandler>();
        services.AddScoped<ListDocumentHoldOverviewQueryHandler>();
        services.AddScoped<IDocumentPurgeEvidenceStore, DocumentPurgeEvidenceStore>();
        services.AddScoped<IDocumentDispositionHistoryStore, DocumentDispositionHistoryStore>();
        services.AddSingleton(new PaymentProtection(new EphemeralDataProtectionProvider()));
        services.AddScoped<PaymentHistoryStore>();
        services.AddTourPersistence();
        services.AddScoped<ICustomerStore, CustomerStore>();
        services.AddScoped<IDocumentRestoreReplayTarget, DocumentRestoreReplayTarget>();
        services.AddScoped<ReplayDocumentDispositionHistoryCommandHandler>();
        services.AddScoped<RecordDocumentDispositionWatermarkCommandHandler>();
        services.AddSingleton(new DocumentDispositionHistorySigning(ExportKeyRing));
        services.AddScoped<ExportDocumentDispositionHistoryCommandHandler>();
        services.AddScoped<IAfterRollback<ExportDocumentDispositionHistoryCommand, Result<DocumentDispositionHistoryExportDto>>, DocumentRejectionRollbackAudit<ExportDocumentDispositionHistoryCommand, Result<DocumentDispositionHistoryExportDto>>>();
        services.AddScoped<ReplayDocumentDispositionHistoryExportCommandHandler>();
        services.AddScoped<IAfterRollback<ReplayDocumentDispositionHistoryExportCommand, Result<GetDocumentDispositionReplayDto>>, DocumentRejectionRollbackAudit<ReplayDocumentDispositionHistoryExportCommand, Result<GetDocumentDispositionReplayDto>>>();
        services.AddScoped<DocumentPurgeRunner>();
        services.AddScoped<PurgeExpiredDraftsCommandHandler>();
        services.AddScoped<PurgeExpiredDocumentIdempotencyEntriesCommandHandler>();
        services.AddScoped<PurgeExpiredDocumentAuditsCommandHandler>();
        return new DocumentHoldPostgreSqlHarness(services.BuildServiceProvider());
    }

    private static DocumentAuditContext AuditContext(string actorId) => DocumentAuditContext.Create(actorId, Guid.CreateVersion7().ToString("N")).Value;

    /// <summary>Gets the log entries written by hold release transaction hooks.</summary>
    public IReadOnlyList<RecordedLog> ReleaseLogs => releaseLogger.Records;

    /// <summary>Places a hold on the lineage of the document as a synthetic actor and returns its identifier.</summary>
    public async Task<Guid> Place(Guid documentId, CancellationToken ct)
    {
        var now = provider.GetRequiredService<TimeProvider>().GetUtcNow();
        var command = new PlaceDocumentHoldCommand(documentId, HoldBasis.LegalClaim, "purpose.claim-001", "authority:case-0001", now.AddDays(90), null, AuditContext("actor-0001"));
        var result = await TryPlace(command, ct);
        result.IsSuccess.ShouldBeTrue();
        return result.Value.Id;
    }

    /// <summary>Runs placement through the Admin transaction and rollback hook.</summary>
    public async Task<Result<Hold>> TryPlace(PlaceDocumentHoldCommand command, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var dbContext = services.GetRequiredService<AdminWriteDbContext>();
        var handler = services.GetRequiredService<PlaceDocumentHoldCommandHandler>();
        var behavior = new AdminTransactionBehavior<PlaceDocumentHoldCommand, Result<Hold>>(
            dbContext,
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AdminTransactionBehavior<PlaceDocumentHoldCommand, Result<Hold>>>.Instance);
        return await behavior.Handle(command, () => handler.Handle(command, ct), ct);
    }

    /// <summary>Releases a hold as a synthetic actor.</summary>
    public async Task Release(Guid documentId, Guid holdId, CancellationToken ct)
    {
        var command = new ReleaseDocumentHoldCommand(documentId, holdId, "reason.case-closed", AuditContext("actor-0002"));
        var result = await TryRelease(command, ct);
        result.IsSuccess.ShouldBeTrue();
    }

    /// <summary>Releases a hold as a synthetic actor and returns the outcome without asserting success.</summary>
    public async Task<Result<Hold>> TryRelease(Guid documentId, Guid holdId, CancellationToken ct) =>
        await TryRelease(new ReleaseDocumentHoldCommand(documentId, holdId, "reason.case-closed", AuditContext("actor-0003")), ct);

    /// <summary>Requests a release as the given actor and returns the outcome without asserting success.</summary>
    public async Task<Result<Hold>> TryRelease(Guid documentId, Guid holdId, string actorId, CancellationToken ct) =>
        await TryRelease(new ReleaseDocumentHoldCommand(documentId, holdId, "reason.case-closed", AuditContext(actorId)), ct);

    /// <summary>Withdraws the pending release request of a hold as the given actor through the Admin transaction and rollback hook.</summary>
    public async Task<Result<Hold>> TryWithdrawRelease(Guid documentId, Guid holdId, string actorId, CancellationToken ct) =>
        await RunResultCommand<WithdrawDocumentHoldReleaseCommand, Hold, WithdrawDocumentHoldReleaseCommandHandler>(
            new WithdrawDocumentHoldReleaseCommand(documentId, holdId, AuditContext(actorId)), ct);

    /// <summary>Approves the pending release request of a hold as the given actor through the Admin transaction and rollback hook.</summary>
    public async Task<Result<Hold>> TryApproveRelease(Guid documentId, Guid holdId, string actorId, CancellationToken ct) =>
        await RunResultCommand<ApproveDocumentHoldReleaseCommand, Hold, ApproveDocumentHoldReleaseCommandHandler>(
            new ApproveDocumentHoldReleaseCommand(documentId, holdId, AuditContext(actorId)), ct);

    /// <summary>Reads every stored release request, pending or decided, ordered by identifier.</summary>
    public async Task<StoredHoldReleaseRequest[]> ReadReleaseRequests(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().DocumentHoldReleaseRequests.AsNoTracking()
            .OrderBy(request => request.Id)
            .Select(request => new StoredHoldReleaseRequest(
                request.Id,
                request.HoldId,
                request.DocumentLineageId,
                request.ProposedBy,
                request.ReasonCode,
                request.ProposedAt,
                request.RequestActiveStaffCount,
                request.ApprovedBy,
                request.ApprovedAt,
                request.ApprovalActiveStaffCount))
            .ToArrayAsync(ct);
    }

    /// <summary>Registers the first subject as the initial staff member and every other subject as an active member, then commits.</summary>
    public async Task SeedStaff(IReadOnlyList<string> subjects, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjects);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var at = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        context.StaffMembers.Add(StaffMember.RegisterInitial(subjects[0], "Initial member", at).Value);
        var active = new List<string> { subjects[0] };
        foreach (var subject in subjects.Skip(1))
        {
            context.StaffMembers.Add(StaffMember.Register(Guid.CreateVersion7(), subject, "Member " + subject, subjects[0], at, ActiveStaff.Of(active)).Value);
            active.Add(subject);
        }

        await context.SaveEntities(ct);
    }

    /// <summary>Counts the stored release requests of a hold, pending or decided.</summary>
    public async Task<int> CountReleaseRequests(Guid holdId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().DocumentHoldReleaseRequests.AsNoTracking()
            .CountAsync(request => request.HoldId == holdId, ct);
    }

    /// <summary>Attempts release through the transaction behavior while a transaction is already open.</summary>
    public async Task<Result<Hold>> TryReleaseInsideTransaction(Guid documentId, Guid holdId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var command = new ReleaseDocumentHoldCommand(documentId, holdId, "reason.case-closed", AuditContext("actor-0003"));
        return await RunRelease(scope.ServiceProvider, command, ct);
    }

    private async Task<Result<Hold>> TryRelease(ReleaseDocumentHoldCommand command, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await RunRelease(scope.ServiceProvider, command, ct);
    }

    private async ValueTask<Result<Hold>> RunRelease(IServiceProvider services, ReleaseDocumentHoldCommand command, CancellationToken ct)
    {
        var context = services.GetRequiredService<AdminWriteDbContext>();
        var handler = services.GetRequiredService<ReleaseDocumentHoldCommandHandler>();
        var behavior = new AdminTransactionBehavior<ReleaseDocumentHoldCommand, Result<Hold>>(
            context, services.GetRequiredService<IServiceScopeFactory>(), releaseLogger);
        return await behavior.Handle(command, () => handler.Handle(command, ct), ct);
    }

    /// <summary>Reads one hold of the lineage of the document through the single-hold handler.</summary>
    public async Task<Result<GetDocumentHoldDto>> Get(Guid documentId, Guid holdId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<GetDocumentHoldQueryHandler>().Handle(new GetDocumentHoldQuery(documentId, holdId), ct);
    }

    /// <summary>Reads every hold of the lineage of the document through the list handler.</summary>
    public async Task<Result<IReadOnlyList<GetDocumentHoldDto>>> List(Guid documentId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ListDocumentHoldsQueryHandler>().Handle(new ListDocumentHoldsQuery(documentId), ct);
    }

    /// <summary>Reads one overview page through the overview handler.</summary>
    public async Task<Result<GetDocumentHoldOverviewPageDto>> Overview(ListDocumentHoldOverviewQuery query, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ListDocumentHoldOverviewQueryHandler>().Handle(query, ct);
    }

    /// <summary>Saves audit records through the unit of work, so each is stamped with its lineage.</summary>
    public async Task SaveAudit(DocumentAuditRecord record, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IDocumentAuditStore>().Add(record);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveEntities(ct);
    }

    /// <summary>Runs the draft purge handler at the given time.</summary>
    public async Task<DocumentPurgeCounts> PurgeDrafts(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PurgeExpiredDraftsCommandHandler>().Handle(new PurgeExpiredDraftsCommand(), ct);
    }

    /// <summary>Runs the idempotency purge handler.</summary>
    public async Task<DocumentPurgeCounts> PurgeIdempotencyEntries(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PurgeExpiredDocumentIdempotencyEntriesCommandHandler>()
            .Handle(new PurgeExpiredDocumentIdempotencyEntriesCommand(), ct);
    }

    /// <summary>Runs the audit purge handler.</summary>
    public async Task<DocumentPurgeCounts> PurgeAudits(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var context = DocumentAuditContext.Create("system:test-purge", Guid.CreateVersion7().ToString("N")).Value;
        return await scope.ServiceProvider.GetRequiredService<PurgeExpiredDocumentAuditsCommandHandler>().Handle(new PurgeExpiredDocumentAuditsCommand(context), ct);
    }

    /// <summary>Runs the idempotency purge in the disposition transaction with one hold check.</summary>
    public async Task<DocumentPurgeCounts> PurgeIdempotency(DateTimeOffset cutoff, CancellationToken ct) =>
        await PurgeIdempotency(cutoff, heldLineages: null, ct);

    /// <summary>Runs the same transaction with a supplied hold check when a test controls the hold timing.</summary>
    public async Task<DocumentPurgeCounts> PurgeIdempotency(DateTimeOffset cutoff, HeldDocumentLineages? heldLineages, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var guard = heldLineages ?? scope.ServiceProvider.GetRequiredService<DocumentHoldGate>().FindHeldLineages;
        var store = scope.ServiceProvider.GetRequiredService<IDocumentIdempotencyRetentionStore>();
        return await scope.ServiceProvider.GetRequiredService<IReadCommittedTransaction>()
            .Execute(() => store.PurgeExpiredEntries(cutoff, guard, ct), ct);
    }

    /// <summary>
    /// Runs the idempotency purge in a transaction that then rolls back, and returns the counts and how many disposition
    /// history entries the transaction saw before the rollback. The harness must be created without retry on failure.
    /// </summary>
    public async Task<(DocumentPurgeCounts Counts, int HistoryEntries)> PurgeIdempotencyAndRollBack(DateTimeOffset cutoff, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var gate = scope.ServiceProvider.GetRequiredService<DocumentHoldGate>();
        var store = scope.ServiceProvider.GetRequiredService<IDocumentIdempotencyRetentionStore>();
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var counts = await store.PurgeExpiredEntries(cutoff, gate.FindHeldLineages, ct);
        var entries = await context.DocumentDispositionEntries.CountAsync(ct);
        await transaction.RollbackAsync(ct);
        return (counts, entries);
    }

    /// <summary>Asks the gate about a lineage outside any transaction.</summary>
    public async Task<IReadOnlySet<Guid>> FindHeldLineagesWithoutTransaction(Guid lineageId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DocumentHoldGate>().FindHeldLineages([lineageId], ct);
    }

    /// <summary>Places a hold in an open transaction and keeps it uncommitted until the returned action commits it.</summary>
    public async Task<Func<Task>> PlaceWithoutCommitting(Guid lineageId, CancellationToken ct)
    {
        var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        var transaction = await context.Database.BeginTransactionAsync(ct);
        var now = TimeProvider.System.GetUtcNow();
        var hold = Hold.Place(DocumentHoldScopes.ForLineage(lineageId), HoldBasis.LegalClaim, "purpose.claim-001", "authority:case-0001", "actor-0001", now, now, now.AddDays(90));
        await scope.ServiceProvider.GetRequiredService<IDispositionHoldStore>().Add(hold, ct);
        await context.SaveChangesAsync(ct);
        return async () =>
        {
            await transaction.CommitAsync(ct);
            await transaction.DisposeAsync();
            await scope.DisposeAsync();
        };
    }

    /// <summary>Runs one guard check over the lineage inside the disposition transaction and returns the held lineages.</summary>
    public async Task<IReadOnlySet<Guid>> CheckInTransaction(Guid lineageId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var gate = scope.ServiceProvider.GetRequiredService<DocumentHoldGate>();
        return await scope.ServiceProvider.GetRequiredService<IReadCommittedTransaction>()
            .Execute(() => gate.FindHeldLineages([lineageId], ct), ct);
    }

    /// <summary>Records a completeness watermark through the Admin transaction as a synthetic exporter.</summary>
    public async Task<Result<DocumentDispositionWatermark>> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct) =>
        await RunResultCommand<RecordDocumentDispositionWatermarkCommand, DocumentDispositionWatermark, RecordDocumentDispositionWatermarkCommandHandler>(
            new RecordDocumentDispositionWatermarkCommand(completeThrough, "system:history-export"), ct);

    /// <summary>Replays an authoritative history snapshot into this database through the Admin transaction.</summary>
    public async Task<Result<DocumentRestoreReplayReport>> Replay(
        DateTimeOffset backupPoint, DocumentDispositionHistorySnapshot authoritative, CancellationToken ct) =>
        await RunResultCommand<ReplayDocumentDispositionHistoryCommand, DocumentRestoreReplayReport, ReplayDocumentDispositionHistoryCommandHandler>(
            new ReplayDocumentDispositionHistoryCommand(backupPoint, authoritative), ct);

    /// <summary>
    /// Exports this database's disposition history through the Admin transaction and returns the bytes of the file the Admin
    /// API writes for it. The audit record of the export carries <paramref name="correlationId" />.
    /// </summary>
    public async Task<Result<byte[]>> ExportFile(DateTimeOffset? since, string correlationId, CancellationToken ct)
    {
        var command = new ExportDocumentDispositionHistoryCommand(since, DocumentAuditContext.Create("actor-0001", correlationId).Value);
        var exported = await RunResultCommand<ExportDocumentDispositionHistoryCommand, DocumentDispositionHistoryExportDto, ExportDocumentDispositionHistoryCommandHandler>(
            command, ct);
        if (exported.IsFailure)
        {
            return exported.ConvertError<DocumentDispositionHistoryExportDto, byte[]>();
        }

        var written = DispositionHistoryFile.Write(exported.Value, ExportFileOptions);
        return written.IsFailure ? written.ConvertError<ReadOnlyMemory<byte>, byte[]>() : Result.Ok(written.Value.ToArray());
    }

    /// <summary>
    /// Reads an export file as the Admin API reads an upload and replays it into this database through the Admin
    /// transaction. The audit record of the replay or of its rejection carries <paramref name="correlationId" />.
    /// </summary>
    public async Task<Result<GetDocumentDispositionReplayDto>> ReplayFile(
        DateTimeOffset backupPoint, byte[] file, string correlationId, CancellationToken ct)
    {
        using var body = new MemoryStream(file, writable: false);
        var read = await DispositionHistoryFile.Read(
            body, ContractConstants.DispositionHistoryExportContentType, new PassingMalwareScanner(), ExportFileOptions, NullLogger.Instance, ct);
        if (read.IsFailure)
        {
            return read.ConvertError<DocumentDispositionHistoryExportDto, GetDocumentDispositionReplayDto>();
        }

        var command = new ReplayDocumentDispositionHistoryExportCommand(backupPoint, read.Value, DocumentAuditContext.Create("actor-0001", correlationId).Value);
        return await RunResultCommand<ReplayDocumentDispositionHistoryExportCommand, GetDocumentDispositionReplayDto, ReplayDocumentDispositionHistoryExportCommandHandler>(
            command, ct);
    }

    /// <summary>
    /// Replaces one identifier in an export file and restates the entry count and the content hash, as someone who can
    /// write the file but does not hold the signing key could. The authentication tag is left as it was.
    /// </summary>
    public static byte[] ForgeFile(byte[] file, Guid replaced, Guid replacement)
    {
        var text = Encoding.UTF8.GetString(file).Replace(replaced.ToString(), replacement.ToString(), StringComparison.Ordinal);
        var changed = JsonSerializer.Deserialize(text, ExportFileOptions.GetTypeInfo<DocumentDispositionHistoryExportDto>())
            ?? throw new InvalidOperationException("The export file did not parse.");
        var export = DocumentDispositionHistoryExportMapper.MapToExport(changed)
            ?? throw new InvalidOperationException("The export file is incomplete.");
        var forged = export with
        {
            ContentSha256 = export.ComputeContentSha256(),
        };
        return DispositionHistoryFile.Write(DocumentDispositionHistoryExportMapper.MapToDto(forged), ExportFileOptions).Value.ToArray();
    }

    /// <summary>Reads this database's disposition history from <paramref name="since" /> with its latest watermark.</summary>
    public async Task<DocumentDispositionHistorySnapshot> ReadHistory(DateTimeOffset since, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDocumentDispositionHistoryStore>().ReadSnapshot(since, ct);
    }

    /// <summary>Reads every hold of the database as its identifier and released state, ordered by identifier.</summary>
    public async Task<(Guid Id, bool IsReleased)[]> ReadHolds(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var holds = await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().Set<Hold>().AsNoTracking()
            .OrderBy(hold => hold.Id)
            .Select(hold => new { hold.Id, Released = hold.ReleasedAt != null })
            .ToArrayAsync(ct);
        return [.. holds.Select(hold => (hold.Id, hold.Released))];
    }

    private async Task<Result<T>> RunResultCommand<TCommand, T, THandler>(TCommand command, CancellationToken ct)
        where T : notnull
        where TCommand : ICommand<Result<T>>
        where THandler : ICommandHandler<TCommand, Result<T>>
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var handler = services.GetRequiredService<THandler>();
        var behavior = new AdminTransactionBehavior<TCommand, Result<T>>(
            services.GetRequiredService<AdminWriteDbContext>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AdminTransactionBehavior<TCommand, Result<T>>>.Instance);
        return await behavior.Handle(command, () => handler.Handle(command, ct), ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await provider.DisposeAsync();
}
