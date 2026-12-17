using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Branding.EntityFrameworkCore.Projection;

namespace ViajantesTurismo.Admin.Infrastructure.Branding;

/// <summary>Registers persistence for the Admin Branding projection, its inbox and its recovery fence.</summary>
internal static class BrandingProjectionPersistenceServiceCollectionExtensions
{
    /// <summary>The schema of the Branding projection tables; a dedicated schema keeps the projection worker's grants narrow.</summary>
    public const string ProjectionSchema = BrandingProjectionStorageOptions.DefaultSchema;

    /// <summary>
    /// Adds the SharedKernel projection store over <see cref="AdminWriteDbContext" />, saving through
    /// <see cref="AdminWriteDbContext.SaveEntities" /> so a lost race surfaces as the stale-write conflict the worker retries.
    /// </summary>
    /// <param name="services">The Admin infrastructure service collection.</param>
    public static void AddBrandingProjectionPersistence(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddBrandingProjectionStore<AdminWriteDbContext>(new BrandingProjectionStorageOptions
        {
            LostRaceRule = AdminUniqueRules.LostRace,
            SaveChanges = static (context, ct) => ((AdminWriteDbContext)context).SaveEntities(ct),
        });
    }
}
