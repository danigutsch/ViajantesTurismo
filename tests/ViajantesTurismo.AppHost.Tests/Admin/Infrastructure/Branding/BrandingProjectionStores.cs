using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Branding;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

/// <summary>Creates the production Branding projection store over a test database context.</summary>
internal static class BrandingProjectionStores
{
    /// <summary>Resolves the registered projection store over <paramref name="dbContext" />, as one worker delivery does.</summary>
    /// <param name="dbContext">The context the store tracks and saves through.</param>
    /// <returns>The projection store.</returns>
    public static IBrandingProjectionStore Create(AdminWriteDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        services.AddBrandingProjectionPersistence();
        return services.BuildServiceProvider().GetRequiredService<IBrandingProjectionStore>();
    }
}
