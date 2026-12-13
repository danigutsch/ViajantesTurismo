using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Admin.Application;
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
    : DbContext(options), IUnitOfWork
{
    private static readonly NpgsqlConstraintViolationParser ViolationParser = new();

    /// <summary>Tour aggregates.</summary>
    public DbSet<Tour> Tours => Set<Tour>();
    /// <summary>Tour retirement audit evidence.</summary>
    public DbSet<TourRetirementAuditRecord> TourRetirementAuditRecords => Set<TourRetirementAuditRecord>();
    /// <summary>The company-wide choices for new tours.</summary>
    public DbSet<TourSettings> TourSettings => Set<TourSettings>();
    /// <summary>Customer aggregates.</summary>
    public DbSet<Customer> Customers => Set<Customer>();
    /// <summary>Travel documents.</summary>
    public DbSet<TravelDocument> TravelDocuments => Set<TravelDocument>();
    /// <summary>The travel facts of document revisions.</summary>
    public DbSet<TravelDocumentRevision> TravelDocumentRevisions => Set<TravelDocumentRevision>();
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
    /// <summary>The staff directory.</summary>
    public DbSet<StaffDirectory> StaffDirectories => Set<StaffDirectory>();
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

    /// <summary>
    /// Saves tracked changes, translating lost races, violated unique rules and document conflicts into exceptions that name them. Every
    /// store saves through it, because a plain save reports a lost race as a database error.
    /// </summary>
    public async Task SaveEntities(CancellationToken ct) =>
        _ = await TranslateConflicts(async ct => await this.SaveChangesTranslatingConflicts(ViolationParser, ct), ct);

    /// <summary>Runs a save that a SharedKernel store performs on this context like <see cref="SaveEntities"/>.</summary>
    /// <typeparam name="T">The result of the save.</typeparam>
    /// <param name="save">The save.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The result of the save.</returns>
    /// <exception cref="DocumentRevisionConflictException">Another writer stored the same document first.</exception>
    /// <exception cref="DocumentBookingEligibilityConflictException">The booking of a new document is not eligible for it.</exception>
    public async Task<T> TranslateConflicts<T>(Func<CancellationToken, Task<T>> save, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(save);

        try
        {
            await DocumentAuditLineage.StampAddedRecords(this, ct);
            return await save(ct);
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == TravelDocumentSchema.SourceUniqueRule)
        {
            throw new DocumentRevisionConflictException(exception);
        }
        catch (DbUpdateException exception) when (TravelDocumentSchema.IsBookingEligibilityConflict(exception))
        {
            throw new DocumentBookingEligibilityConflictException(exception);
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
        modelBuilder.ApplyConfiguration(new TourSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new BookingConfiguration());
        modelBuilder.ApplyConfiguration(new TravelDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new TravelDocumentRevisionConfiguration());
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
        modelBuilder.ApplyConfiguration(new StaffDirectoryConfiguration());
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
