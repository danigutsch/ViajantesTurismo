using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using Microsoft.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Read-only DbContext optimized for query operations following CQRS pattern.
/// Configured with NoTracking behavior for improved performance.
/// </summary>
internal sealed class AdminReadDbContext(
    DbContextOptions<AdminReadDbContext> options,
    IEnumerable<IDbContextConfiguration<AdminReadDbContext>>? configurations = null) : DbContext(options)
{
    /// <summary>Tours queried without tracking.</summary>
    public DbSet<Tour> Tours => Set<Tour>();
    /// <summary>The company-wide choices for new tours, queried without tracking.</summary>
    public DbSet<TourSettings> TourSettings => Set<TourSettings>();
    /// <summary>Customers queried without tracking.</summary>
    public DbSet<Customer> Customers => Set<Customer>();
    /// <summary>Travel documents queried without tracking.</summary>
    public DbSet<TravelDocument> TravelDocuments => Set<TravelDocument>();
    /// <summary>Metadata evidence from the document audit retention job.</summary>
    public DbSet<DocumentAuditPurgeRecord> DocumentAuditPurgeRecords => Set<DocumentAuditPurgeRecord>();
    /// <summary>Metadata evidence from the draft and idempotency retention jobs.</summary>
    public DbSet<DocumentRetentionPurgeRecord> DocumentRetentionPurgeRecords => Set<DocumentRetentionPurgeRecord>();
    /// <summary>Staff directory members queried without tracking.</summary>
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    /// <summary>Data-subject request cases queried without tracking.</summary>
    public DbSet<SubjectRequestCase> SubjectRequestCases => Set<SubjectRequestCase>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.ApplyConfiguration(new PaymentAccountConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentInstructionConfiguration());
        modelBuilder.ApplyConfiguration(new TourConfiguration());
        modelBuilder.ApplyConfiguration(new TourSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new BookingConfiguration());
        modelBuilder.ApplyConfiguration(new TravelDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new TravelDocumentRevisionConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentArtifactBodyConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentAuditPurgeConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentRetentionPurgeConfiguration());
        modelBuilder.ApplyConfiguration(new StaffDirectoryConfiguration());
        modelBuilder.ApplyConfiguration(new StaffMemberConfiguration());
        modelBuilder.ApplyConfiguration(new SubjectRequestCaseConfiguration());

        foreach (var configuration in configurations ?? [])
        {
            configuration.ConfigureModel(modelBuilder);
        }
    }

    public override int SaveChanges()
    {
        throw new InvalidOperationException("This context is read-only. Use AdminWriteDbContext for write operations.");
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct)
    {
        throw new InvalidOperationException("This context is read-only. Use AdminWriteDbContext for write operations.");
    }
}
