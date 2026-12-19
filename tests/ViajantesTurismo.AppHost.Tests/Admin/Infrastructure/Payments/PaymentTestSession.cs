using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Mediator.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Test host that wires payment, document and tour services against a PostgreSQL database and exposes them for scenarios.</summary>
internal sealed class PaymentTestSession : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private AdminWriteDbContext Context => _provider.GetRequiredService<AdminWriteDbContext>();
    private PaymentTestSession(ServiceProvider provider) => _provider = provider;

    /// <summary>Builds a session whose services use <paramref name="connectionString" />, <paramref name="protection" />, <paramref name="clock" /> and <paramref name="interceptors" />.</summary>
    internal static PaymentTestSession Create(string connectionString, PaymentProtection protection, TimeProvider clock, params IInterceptor[] interceptors)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.AddApplication();
        var services = builder.Services;
        services.AddMediator();
        services.AddUniqueViolationHandling(AdminUniqueRules.Map);
        // WHY: the Branding projection tables belong to the Admin model that the migrations describe; only the store is replaced.
        services.AddBrandingProjectionPersistence();
        services.Replace(ServiceDescriptor.Singleton<SharedKernel.Branding.Projection.IBrandingProjectionStore, PaymentTestBrandingProjection>());
        services.AddSingleton(clock);
        services.AddSingleton(protection);
        services.AddSingleton(new PaymentBusinessCalendar(clock, TimeZoneInfo.Utc));
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddIntegrationEvents<AdminWriteDbContext>()
            .WithOutbox()
            .WithPostgreSqlTransportProducer(IntegrationEventConsumerNames.Catalog);
        services.AddDbContext<AdminWriteDbContext>((provider, options) => options.UseNpgsql(connectionString).AddInterceptors(interceptors).UseRecordVersions());
        services.AddScoped<DbContext>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        // WHY: this fixture omits messaging mappings, so its model must stay out of EF's shared provider cache.
        services.AddDbContext<AdminReadDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .AddInterceptors(interceptors)
            .EnableServiceProviderCaching(false));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AdminWriteDbContext>());
        services.AddScoped<IAfterRollback<DownloadPaymentInstructionsCommand, Result<FinalizedDocumentArtifact>>, PaymentInstructionDownloadRollbackAudit>();
        services.AddScoped<IPaymentAccountStore, PaymentAccountStore>();
        services.AddScoped<IPaymentAccountQueryService, PaymentAccountQueryService>();
        services.AddScoped<PaymentHistoryStore>();
        services.AddScoped<IPaymentHistoryStore>(provider => provider.GetRequiredService<PaymentHistoryStore>());
        services.AddTourPersistence();
        services.AddDocumentPersistence();
        services.AddDocumentWorkflowReader<AdminReadDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddScoped<IDocumentDispositionHistoryStore, DocumentDispositionHistoryStore>();
        services.AddScoped<IDocumentQueryService, DocumentQueryService>();
        services.Replace(ServiceDescriptor.Singleton<IDocumentSourceVersionReader, UnexpectedContractSourceVersionReader>());
        services.AddScoped<IPaymentInstructionStore, PaymentInstructionStore>();
        services.AddScoped<IPaymentFinancialQueryService, PaymentFinancialQueryService>();
        services.AddScoped<IStaffDirectoryStore, StaffDirectoryStore>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, StaffDirectoryAuditRecord>();
        services.AddSaveChangesAuditTrailSink<AdminWriteDbContext, SubjectRequestAuditRecord>();
        return new PaymentTestSession(services.BuildServiceProvider());
    }

    /// <summary>Applies EF migrations, up to <paramref name="target" /> when given, otherwise to the latest.</summary>
    public async Task Migrate(CancellationToken ct, string? target = null) => await Context.GetService<IMigrator>().MigrateAsync(target, ct);
    /// <summary>Adds the tour, saves payment history for bookings that have one, and commits.</summary>
    public async Task Seed(Tour tour, CancellationToken ct)
    {
        Context.Tours.Add(tour);
        foreach (var booking in tour.Bookings.Where(item => item.FinancialHistory is not null))
        {
            _provider.GetRequiredService<IPaymentHistoryStore>().Save(tour, booking.Id);
        }
        await Context.SaveEntities(ct);
    }
    /// <summary>Saves the payment account and commits.</summary>
    public async Task SeedAccount(PaymentAccount account, CancellationToken ct)
    {
        _provider.GetRequiredService<IPaymentAccountStore>().Add(account);
        await Context.SaveEntities(ct);
    }
    /// <summary>Registers the first subject as the initial staff member and every other subject as an active member, then commits.</summary>
    public async Task SeedStaff(IReadOnlyList<string> subjects, DateTimeOffset at, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjects);
        var initial = StaffMember.RegisterInitial(subjects[0], "Initial member", at).Value;
        Context.StaffDirectories.Add(StaffDirectory.Create());
        Context.StaffMembers.Add(initial);
        var active = new List<string> { subjects[0] };
        foreach (var subject in subjects.Skip(1))
        {
            var member = StaffMember.Register(Guid.CreateVersion7(), subject, "Member " + subject, StaffRole.Admin, subjects[0], at, ActiveStaff.Of(active)).Value;
            Context.StaffMembers.Add(member);
            active.Add(subject);
        }

        await Context.SaveEntities(ct);
    }
    /// <summary>Deactivates an active staff member as another member, then commits.</summary>
    public async Task DeactivateStaff(string subject, string actorId, DateTimeOffset at, CancellationToken ct)
    {
        _ = await Context.StaffDirectories.SingleAsync(ct);
        var members = await Context.StaffMembers.ToListAsync(ct);
        var current = ActiveStaff.Of(members.Where(member => member.IsActive).Select(member => member.SubjectId));
        members.Single(member => member.SubjectId == subject).Deactivate(StaffDeactivationReason.Other, actorId, at, current).IsSuccess.ShouldBeTrue();
        await Context.SaveEntities(ct);
    }

    /// <summary>Reads the traveler customer IDs a document revision recorded when it was generated.</summary>
    public async Task<IReadOnlyList<Guid>> ReadRevisionTravelers(Guid documentId, CancellationToken ct) =>
        (await _provider.GetRequiredService<IDocumentStore>().GetByDocumentId(documentId, ct))
            .ShouldNotBeNull().GetFacts(documentId).ShouldNotBeNull().TravelerCustomerIds;

    /// <summary>Resolves the payment instruction workflow.</summary>
    public PaymentInstructionWorkflow Instructions => _provider.GetRequiredService<PaymentInstructionWorkflow>();

    /// <summary>Counts instruction documents loaded through the tracked write model.</summary>
    public int TrackedInstructionRevisions => Context.ChangeTracker.Entries<TravelDocument>().Count(entry => entry.Entity.RequiresPaymentInstructionWorkflow);

    /// <summary>Reads persisted metadata-only audit evidence for an instruction.</summary>
    public async Task<IReadOnlyList<PaymentInstructionAuditMetadata>> ReadInstructionAudits(Guid documentId, CancellationToken ct) =>
        await _provider.GetRequiredService<IPaymentInstructionStore>().GetAudits(documentId, ct);

    /// <summary>Persists accumulated instruction audits through the same store as a command.</summary>
    public async Task SeedInstructionAudits(Guid bookingId, IEnumerable<PaymentInstructionAuditMetadata> audits, CancellationToken ct)
    {
        var store = _provider.GetRequiredService<IPaymentInstructionStore>();
        foreach (var audit in audits)
        {
            store.AddAudit(bookingId, audit);
        }

        await Context.SaveEntities(ct);
    }

    /// <summary>Reads the protected snapshot of a payment instruction revision through the instruction store.</summary>
    public async Task<PaymentInstructionSnapshot?> ReadInstructionSnapshot(Guid documentId, CancellationToken ct) =>
        await _provider.GetRequiredService<IPaymentInstructionStore>().GetSnapshot(documentId, ct);

    /// <summary>Reads the lineage version and retirement of a payment instruction revision through the instruction store.</summary>
    public async Task<(long Version, bool IsRetired)?> ReadInstructionDocumentState(Guid documentId, CancellationToken ct) =>
        await _provider.GetRequiredService<IPaymentInstructionStore>().GetDocumentState(documentId, ct);

    /// <summary>Reads the decrypted finalized artifact of a payment instruction revision through the instruction store.</summary>
    public async Task<byte[]?> ReadInstructionArtifact(Guid documentId, CancellationToken ct) =>
        await _provider.GetRequiredService<IPaymentInstructionStore>().GetArtifact(documentId, ct);

    /// <summary>
    /// Replaces the protected snapshot of an instruction with a rewritten state under the same key, and optionally its row columns.
    /// </summary>
    internal async Task RewriteInstructionSnapshot(
        Guid documentId,
        Func<PaymentInstructionSnapshotState, PaymentInstructionSnapshotState?> rewrite,
        Action<PaymentInstructionRow>? rewriteRow,
        CancellationToken ct)
    {
        var protector = _provider.GetRequiredService<PaymentProtection>().InstructionSnapshots;
        var key = documentId.ToString("N");
        _ = (await _provider.GetRequiredService<IDocumentStore>().GetByDocumentId(documentId, ct)).ShouldNotBeNull();
        var row = await Context.Set<PaymentInstructionRow>().SingleAsync(item => item.DocumentId == documentId, ct);
        var state = JsonSerializer.Deserialize(
            protector.Unprotect(key, row.ProtectedSnapshot), PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState);
        var rewritten = rewrite(state.ShouldNotBeNull());
        row.ProtectedSnapshot = protector.Protect(
            key, JsonSerializer.SerializeToUtf8Bytes(rewritten, PaymentPersistenceJsonContext.Default.PaymentInstructionSnapshotState));
        rewriteRow?.Invoke(row);
        await SaveBypassingStorageGuards(ct);
    }

    /// <summary>
    /// Saves like a storage-level corruption would: the append-only and version triggers do not fire for this one transaction,
    /// so the reads under test are the only remaining check.
    /// </summary>
    private async Task SaveBypassingStorageGuards(CancellationToken ct)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(ct);
        _ = await Context.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica", ct);
        _ = await Context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Replaces the protected state of a payment account under the same key, and optionally its row columns.</summary>
    internal async Task RewriteAccount(
        Guid accountId,
        Func<PaymentAccountState, PaymentAccountState?> rewrite,
        Action<PaymentAccountRow>? rewriteRow,
        CancellationToken ct)
    {
        var protector = _provider.GetRequiredService<PaymentProtection>().Accounts;
        var key = accountId.ToString("N");
        var row = await Context.Set<PaymentAccountRow>().SingleAsync(item => item.Id == accountId, ct);
        var state = JsonSerializer.Deserialize(
            protector.Unprotect(key, row.ProtectedState), PaymentPersistenceJsonContext.Default.PaymentAccountState);
        var rewritten = rewrite(state.ShouldNotBeNull());
        row.ProtectedState = protector.Protect(
            key, JsonSerializer.SerializeToUtf8Bytes(rewritten, PaymentPersistenceJsonContext.Default.PaymentAccountState));
        rewriteRow?.Invoke(row);
        await SaveBypassingStorageGuards(ct);
    }

    /// <summary>Replaces the protected financial history of a booking under the same key, and optionally its row columns.</summary>
    internal async Task RewriteFinancialHistory(
        Guid bookingId,
        Func<BookingFinancialState, BookingFinancialState?> rewrite,
        Action<PaymentHistoryRow>? rewriteRow,
        CancellationToken ct)
    {
        var protector = _provider.GetRequiredService<PaymentProtection>().Ledgers;
        var key = bookingId.ToString("N");
        await Context.Tours.Include(tour => tour.Bookings).Where(tour => tour.Bookings.Any(booking => booking.Id == bookingId)).LoadAsync(ct);
        var row = await Context.Set<PaymentHistoryRow>().SingleAsync(item => item.BookingId == bookingId, ct);
        var state = JsonSerializer.Deserialize(
            protector.Unprotect(key, row.ProtectedState), PaymentPersistenceJsonContext.Default.BookingFinancialState);
        var rewritten = rewrite(state.ShouldNotBeNull());
        row.ProtectedState = protector.Protect(
            key, JsonSerializer.SerializeToUtf8Bytes(rewritten, PaymentPersistenceJsonContext.Default.BookingFinancialState));
        rewriteRow?.Invoke(row);
        await SaveBypassingStorageGuards(ct);
    }

    /// <summary>Stores a booking of its own tour with one drafted payment schedule and returns the command that approves it.</summary>
    public async Task<ApproveBookingPaymentScheduleCommand> DraftSchedule(string name, CancellationToken ct)
    {
        var tour = EntityBuilders.BuildTour(new TourOptions(name, name, Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var bookingId = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.Id;
        await Seed(tour, ct);
        var schedule = new CreatePaymentScheduleDto
        {
            ExpectedVersion = 0,
            Obligation = 100m,
            Installments = [new PaymentInstallmentDto { Amount = 100m, DueDate = new DateOnly(2030, 1, 10) }]
        };
        var drafted = await Send(new DraftBookingPaymentScheduleCommand(bookingId, schedule, "owner", IdempotencyKey.From(name + "-draft")), ct);
        var approval = new ApproveFinancialRecordDto { ExpectedVersion = 1, Reason = FinancialReasonDto.InitialObligation, Confirmed = true };
        return new ApproveBookingPaymentScheduleCommand(bookingId, drafted.Value, approval, "owner", IdempotencyKey.From(name + "-approve"));
    }

    /// <summary>Dispatches a payment command through the production mediator pipeline.</summary>
    public async ValueTask<Result<Guid>> Send(ICommand<Result<Guid>> command, CancellationToken ct) =>
        await _provider.GetRequiredService<ISender>().Send(command, ct);

    /// <summary>Dispatches a tour or booking command through the same mediator pipeline.</summary>
    public async ValueTask<Result> Send(ICommand<Result> command, CancellationToken ct) =>
        await _provider.GetRequiredService<ISender>().Send(command, ct);

    /// <summary>Reads the metadata persisted on a finalized payment document revision.</summary>
    internal async Task<StoredArtifactProvenance> ReadArtifactProvenance(Guid documentId, CancellationToken ct) =>
        await Context.Database.SqlQuery<StoredArtifactProvenance>($"""
            SELECT "ArtifactRendererVersion" AS "RendererVersion",
                "ArtifactMediaType" AS "ContentType",
                "ArtifactRetentionPolicyId" AS "RetentionPolicy",
                "RetentionExpiresAt"
            FROM document_workflow.revisions
            WHERE "Id" = {documentId}
            """).SingleAsync(ct);
    /// <summary>Reads the finalization that the disposition history records for a document revision, and the digest the revision stores.</summary>
    public async Task<(DocumentDispositionEntry Entry, string? SealedSha256)> ReadRecordedFinalization(Guid documentId, CancellationToken ct)
    {
        var entry = await Context.DocumentDispositionEntries.AsNoTracking()
            .SingleAsync(candidate => candidate.Kind == DocumentDispositionKind.RevisionFinalized && candidate.TargetId == documentId, ct);
        var sealedSha256 = await _provider.GetRequiredService<DocumentWorkflowReader<AdminWriteDbContext>>().Revisions
            .Where(revision => revision.Id == documentId)
            .Select(revision => revision.ArtifactSha256)
            .SingleAsync(ct);
        return (entry, sealedSha256);
    }
    /// <summary>Reads the void that the disposition history records for a document revision; a revision has at most one.</summary>
    public async Task<DocumentDispositionEntry> ReadRecordedVoid(Guid documentId, CancellationToken ct) =>
        await Context.DocumentDispositionEntries.AsNoTracking()
            .SingleAsync(candidate => candidate.Kind == DocumentDispositionKind.RevisionVoided && candidate.TargetId == documentId, ct);
    /// <summary>Counts persisted payment account rows.</summary>
    public async Task<int> AccountCount(CancellationToken ct) => await Context.Set<PaymentAccountRow>().CountAsync(ct);
    /// <summary>Counts persisted payment audit rows.</summary>
    public async Task<int> AuditCount(CancellationToken ct) => await Context.Set<PaymentAuditRow>().CountAsync(ct);
    /// <summary>Reads the single persisted financial details access audit for a test actor.</summary>
    public async Task<(Guid BookingId, long Revision, string ActorId, string Reason)> ReadFinancialAccessAudit(string actorId, CancellationToken ct)
    {
        var audit = await Context.Set<PaymentAuditRow>().AsNoTracking().SingleAsync(
            row => row.ActorId == actorId && row.Operation == "FinancialSensitiveAccess", ct);
        return (audit.ResourceId, audit.Revision, audit.ActorId, audit.Reason);
    }
    /// <summary>Reads the protected (encrypted) state bytes stored for the payment account with <paramref name="id" />.</summary>
    public async Task<byte[]> AccountCiphertext(Guid id, CancellationToken ct) => await Context.Set<PaymentAccountRow>().Where(row => row.Id == id).Select(row => row.ProtectedState).SingleAsync(ct);
    /// <summary>Loads the tour that contains the booking with <paramref name="bookingId" />, or null when none exists.</summary>
    public async Task<Tour?> ReloadTour(Guid bookingId, CancellationToken ct) => await _provider.GetRequiredService<ITourStore>().GetByBookingId(bookingId, ct);
    /// <summary>Resolves the payment account query service.</summary>
    public IPaymentAccountQueryService Accounts => _provider.GetRequiredService<IPaymentAccountQueryService>();
    /// <summary>Resolves the payment financial query service.</summary>
    public IPaymentFinancialQueryService Financials => _provider.GetRequiredService<IPaymentFinancialQueryService>();
    /// <summary>Disposes the underlying service provider.</summary>
    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();
}
