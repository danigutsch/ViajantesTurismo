using System.Data;
using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Customers;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Operations;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Tracking DbContext for write operations; also the unit of work that commits aggregate changes.
/// </summary>
/// <param name="options">EF Core options for this context.</param>
/// <param name="configurations">Optional extra model and convention configurations contributed by SharedKernel modules.</param>
internal sealed class AdminWriteDbContext(
    DbContextOptions<AdminWriteDbContext> options,
    IEnumerable<IDbContextConfiguration<AdminWriteDbContext>>? configurations = null)
    : DbContext(options), IUnitOfWork, IReadCommittedTransaction
{
    private static readonly NpgsqlUniqueViolationParser UniqueViolationParser = new();

    /// <summary>Tour aggregates.</summary>
    public DbSet<Tour> Tours => Set<Tour>();
    /// <summary>Tour retirement audit evidence.</summary>
    public DbSet<TourRetirementAuditRecord> TourRetirementAuditRecords => Set<TourRetirementAuditRecord>();
    /// <summary>Customer aggregates.</summary>
    public DbSet<Customer> Customers => Set<Customer>();
    /// <summary>Document lineages.</summary>
    public DbSet<DocumentLineage> DocumentLineages => Set<DocumentLineage>();
    /// <summary>Document drafts.</summary>
    public DbSet<DocumentDraft> DocumentDrafts => Set<DocumentDraft>();
    /// <summary>Document audit records.</summary>
    public DbSet<DocumentAuditRecord> DocumentAuditRecords => Set<DocumentAuditRecord>();
    /// <summary>Document audit purge evidence.</summary>
    public DbSet<DocumentAuditPurgeRecord> DocumentAuditPurgeRecords => Set<DocumentAuditPurgeRecord>();
    /// <summary>Draft and idempotency purge evidence.</summary>
    public DbSet<DocumentRetentionPurgeRecord> DocumentRetentionPurgeRecords => Set<DocumentRetentionPurgeRecord>();
    /// <summary>Append-only document disposition history entries.</summary>
    public DbSet<DocumentDispositionEntry> DocumentDispositionEntries => Set<DocumentDispositionEntry>();
    /// <summary>Append-only completeness watermarks of the document disposition history.</summary>
    public DbSet<DocumentDispositionWatermark> DocumentDispositionWatermarks => Set<DocumentDispositionWatermark>();
    /// <summary>Staff directory members.</summary>
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    /// <summary>Staff directory audit evidence.</summary>
    public DbSet<StaffDirectoryAuditRecord> StaffDirectoryAuditRecords => Set<StaffDirectoryAuditRecord>();
    /// <summary>Disposition hold release requests and approvals.</summary>
    public DbSet<DocumentHoldReleaseRequest> DocumentHoldReleaseRequests => Set<DocumentHoldReleaseRequest>();
    /// <summary>Data-subject request cases.</summary>
    public DbSet<SubjectRequestCase> SubjectRequestCases => Set<SubjectRequestCase>();
    /// <summary>Data-subject request audit evidence.</summary>
    public DbSet<SubjectRequestAuditRecord> SubjectRequestAuditRecords => Set<SubjectRequestAuditRecord>();

    async Task<T> IReadCommittedTransaction.Execute<T>(Func<Task<T>> unit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(unit);

        ChangeTracker.Clear();
        await using var transaction = await Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var result = await unit();
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Not supported, so that no save can skip the version of a changed tour or customer.</summary>
    /// <param name="acceptAllChangesOnSuccess">Not used.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Save the Admin write context asynchronously.");

    /// <summary>
    /// Saves tracked changes whichever store starts the save: raises the version of each changed tour and customer, and reports a lost
    /// race for a version or an identifier.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AggregateVersions.Raise(this);
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (AggregateVersions.IsLostRace(exception))
        {
            throw new ConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception) when (StaffSchema.IsInitialMemberRace(exception))
        {
            throw new ConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception) when (CallerSentIds.IsRepeatedCreate(exception))
        {
            throw new UniqueConstraintViolationException(CallerSentIds.Rule, exception);
        }
    }

    /// <summary>Saves tracked changes, translating unique-constraint and revision conflicts into domain conflict exceptions.</summary>
    public async Task SaveEntities(CancellationToken ct)
    {
        try
        {
            await DocumentAuditLineage.StampAddedRecords(this, ct);
            _ = await this.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct);
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == CustomerSchema.EmailUniqueRule)
        {
            throw new CustomerEmailConflictException(exception);
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == DocumentDraftSchema.RevisionUniqueRule)
        {
            throw new DocumentRevisionConflictException(exception);
        }
        catch (DbUpdateException exception) when (DocumentDraftSchema.IsBookingEligibilityConflict(exception))
        {
            throw new DocumentBookingEligibilityConflictException(exception);
        }
        catch (DbUpdateException exception) when (DocumentDraftSchema.IsDuplicateArtifactConflict(exception))
        {
            throw new DocumentRevisionConflictException(exception);
        }
        catch (Npgsql.PostgresException exception) when (DocumentDraftSchema.IsActiveFinalizedLineageConflict(exception))
        {
            throw new DocumentRevisionConflictException(exception);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        if (configurations is not null)
        {
            foreach (var configuration in configurations)
            {
                configuration.ConfigureConventions(configurationBuilder);
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.ApplyConfiguration(new PaymentAccountConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentInstructionConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentAuditConfiguration());
        modelBuilder.ApplyConfiguration(new TourConfiguration());
        modelBuilder.ApplyConfiguration(new TourRetirementAuditConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new BookingConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentLineageConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentDraftConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentArtifactBodyConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentAuditConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentAuditPurgeConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentRetentionPurgeConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentDispositionEntryConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentDispositionWatermarkConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentMaintenanceControlAuditConfiguration());
        modelBuilder.ApplyConfiguration(new MessagingControlAuditConfiguration());
        modelBuilder.ApplyConfiguration(new BrandingProjectionConfiguration());
        modelBuilder.ApplyConfiguration(new BrandingInboxConfiguration());
        modelBuilder.ApplyConfiguration(new BrandingRecoveryConfiguration());
        modelBuilder.ApplyConfiguration(new BrandingRecoveryAuditConfiguration());
        modelBuilder.ApplyConfiguration(new StaffMemberConfiguration());
        modelBuilder.ApplyConfiguration(new StaffDirectoryAuditConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentHoldReleaseRequestConfiguration());
        modelBuilder.ApplyConfiguration(new BrandingRecoveryActionConfiguration());
        modelBuilder.ApplyConfiguration(new SubjectRequestCaseConfiguration());
        modelBuilder.ApplyConfiguration(new SubjectRequestAuditConfiguration());
        if (configurations is not null)
        {
            foreach (var configuration in configurations)
            {
                configuration.ConfigureModel(modelBuilder);
            }
        }
    }
}
