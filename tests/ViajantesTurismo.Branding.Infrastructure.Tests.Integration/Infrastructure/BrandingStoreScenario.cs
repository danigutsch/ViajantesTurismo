using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using SharedKernel.Messaging;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration.Infrastructure;

/// <summary>
/// Runs the Branding settings store against an in-memory database with the real Branding outbox.
/// </summary>
internal sealed class BrandingStoreScenario : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly List<IServiceScope> scopes = [];

    private BrandingStoreScenario(ServiceProvider provider)
    {
        this.provider = provider;
    }

    /// <summary>Creates a scenario backed by a fresh in-memory database, optionally observing every save.</summary>
    public static BrandingStoreScenario Create(IInterceptor? interceptor = null)
    {
        var databaseName = Guid.CreateVersion7().ToString("N");
        var root = new InMemoryDatabaseRoot();
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<BrandingDbContext>(options =>
        {
            _ = options
                .UseInMemoryDatabase(databaseName, root)
                .EnableServiceProviderCaching(false);
            if (interceptor is not null)
            {
                _ = options.AddInterceptors(interceptor);
            }
        });
        services.AddKeyedSingleton<IIntegrationEventSerializer, BrandingIntegrationEventSerializer>(typeof(BrandingDbContext));
        services.ConfigureIntegrationEventStorage<BrandingDbContext>(
            BrandingInfrastructureDependencyInjection.ConfigureBrandingIntegrationEventStorage);
        services.AddIntegrationEventOutbox<BrandingDbContext>();
        services.AddScoped<EfBrandingSettingsStore>();

        return new BrandingStoreScenario(services.BuildServiceProvider());
    }

    /// <summary>Creates a store with its own unit of work, like one request.</summary>
    public EfBrandingSettingsStore CreateStore()
    {
        var scope = provider.CreateScope();
        scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<EfBrandingSettingsStore>();
    }

    /// <summary>Starts Branding revisions through the host bootstrap entry point, in its own unit of work.</summary>
    public async Task BootstrapRevisions(CancellationToken ct)
    {
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.BootstrapBrandingRevisions(ct);
    }

    /// <summary>Deletes every stored logo row, leaving the settings that reference them.</summary>
    public async Task RemoveStoredLogos(CancellationToken ct)
    {
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BrandingDbContext>();
        dbContext.BrandingLogos.RemoveRange(dbContext.BrandingLogos);
        _ = await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>Seeds a row with overridden stored values to exercise the verified read path.</summary>
    public async Task SeedStoredLogo(BrandingLogo logo, byte[] storedBytes, string storedContentType, CancellationToken ct)
    {
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BrandingDbContext>();
        var row = BrandingLogoRecord.Create(logo, DateTimeOffset.UnixEpoch);
        var entry = dbContext.BrandingLogos.Add(row);
        entry.Property(item => item.Content).CurrentValue = storedBytes;
        entry.Property(item => item.ContentType).CurrentValue = storedContentType;
        _ = await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>Reads the persisted settings row, revisions ordered by source revision, and outbox envelopes.</summary>
    public BrandingStoreSnapshot ReadSnapshot()
    {
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BrandingDbContext>();
        var current = dbContext.BrandingSettings.AsNoTracking().SingleOrDefault();
        var revisions = dbContext.BrandingSettingsRevisions.AsNoTracking()
            .OrderBy(revision => revision.SourceRevision)
            .ToArray();
        var outboxType = dbContext.Model.GetEntityTypes()
            .Single(entity => typeof(IIntegrationEventOutboxMessage).IsAssignableFrom(entity.ClrType))
            .ClrType;
        var outbox = ((IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!
                .MakeGenericMethod(outboxType)
                .Invoke(dbContext, null)!)
            .AsEnumerable()
            .Select(ReadEnvelope)
            .ToArray();

        return new BrandingStoreSnapshot(current, revisions, outbox);
    }

    // The SharedKernel outbox row type is internal; it exposes the saved envelope through its Envelope property.
    private static EventEnvelope ReadEnvelope(object row) =>
        row.GetType().GetProperty("Envelope")
            .ShouldNotBeNull("The outbox row exposes no Envelope property.")
            .GetValue(row)
            .ShouldBeAssignableTo<EventEnvelope>()
            .ShouldNotBeNull();

    /// <summary>Disposes all store scopes and the service provider.</summary>
    public void Dispose()
    {
        foreach (var scope in scopes)
        {
            scope.Dispose();
        }

        provider.Dispose();
    }
}
