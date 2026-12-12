using Microsoft.Extensions.DependencyInjection;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Branding;

namespace ViajantesTurismo.AppHost.Tests.Branding.Infrastructure;

/// <summary>Runs the Branding infrastructure's host-owned PostgreSQL paths against a migration scenario database.</summary>
internal static class BrandingInfrastructurePostgreSqlScenario
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Starts the logo reclamation service with a clock fixed at <paramref name="now" />, waits for its first drain
    /// cycle to finish, and stops it.
    /// </summary>
    /// <returns>The rows each batch of the cycle deleted, ending with the empty batch that finished it.</returns>
    public static async Task<int[]> RunLogoReclamationCycle(
        BrandingPostgreSqlMigrationScenario database, DateTimeOffset now, CancellationToken ct)
    {
        var drain = new BrandingLogoReclamationDrain();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMetrics();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
        services.AddScoped(_ => database.CreateDbContext(drain));
        services.AddSingleton<BrandingLogoReclamationHostedService>();
        var provider = services.BuildServiceProvider();
        await using var providerLifetime = provider.ConfigureAwait(false);
        var service = provider.GetRequiredService<BrandingLogoReclamationHostedService>();

        await service.StartAsync(ct);
        try
        {
            return await drain.Completed.WaitAsync(DrainTimeout, ct);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }
}
