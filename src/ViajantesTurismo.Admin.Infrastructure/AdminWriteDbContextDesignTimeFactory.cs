using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Creates <see cref="AdminWriteDbContext" /> for EF Core tooling and migration bundles; only commands that use a database need its connection string.</summary>
internal sealed class AdminWriteDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AdminWriteDbContext>
{
    /// <summary>Initializes the factory.</summary>
    public AdminWriteDbContextDesignTimeFactory()
    {
    }

    /// <summary>Builds a context for the Admin connection string of the environment, if any, with the SharedKernel EF configurations registered.</summary>
    public AdminWriteDbContext CreateDbContext(string[] args)
    {
        var services = new ServiceCollection();
        services.AddDomainEventDispatch<AdminWriteDbContext>();
        services.AddIdempotencyStore<AdminWriteDbContext>();
        services.AddAdminDispositionHolds();
        services.AddDocumentWorkflowStorage<AdminWriteDbContext>(DocumentArtifactBodyStorage.Configure);
        services.AddBrandingProjectionPersistence();
        services.AddIntegrationEvents<AdminWriteDbContext>()
            .WithOutbox()
            .WithPostgreSqlTransportProducer(IntegrationEventConsumerNames.Catalog);

        using var serviceProvider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable($"ConnectionStrings__{ResourceNames.AdminDatabase}"))
            .UseRecordVersions()
            .Options;

        return new AdminWriteDbContext(
            options,
            serviceProvider.GetServices<IDbContextConfiguration<AdminWriteDbContext>>());
    }
}
