using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Branding.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>
/// Owns a Branding context built through the store registration. The Branding model comes from that registration; a context
/// built without it, or without the outbox, has an incomplete model, and EF Core would keep that model for every later Branding
/// context of the run.
/// </summary>
internal sealed class BrandingContextScope : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;

    private BrandingContextScope(ServiceProvider provider)
    {
        this.provider = provider;
        scope = provider.CreateScope();
        Context = scope.ServiceProvider.GetRequiredService<BrandingDbContext>();
    }

    /// <summary>Gets the Branding context with its full model.</summary>
    public BrandingDbContext Context
    {
        get;
    }

    /// <summary>Creates a scope over a new uniquely named in-memory Branding database.</summary>
    /// <returns>The scope; dispose it to release the context.</returns>
    public static BrandingContextScope Create()
    {
        var services = new ServiceCollection();
        services.AddDbContext<BrandingDbContext>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services.AddIntegrationEvents<BrandingDbContext>()
            .WithStorage(BrandingInfrastructureDependencyInjection.ConfigureBrandingIntegrationEventStorage)
            .WithOutbox();
        services.AddBrandingStore<BrandingDbContext>(BrandingDefaults.CreateStoreOptions());
        return new BrandingContextScope(services.BuildServiceProvider());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
    }
}
