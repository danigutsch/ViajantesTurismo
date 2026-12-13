using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>Registers persistence for the Tour aggregate, its bookings and the tour settings.</summary>
internal static class TourPersistenceServiceCollectionExtensions
{
    /// <summary>Adds the scoped stores and the settings query.</summary>
    /// <param name="services">The Admin infrastructure service collection.</param>
    public static void AddTourPersistence(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<ITourStore, TourStore>();
        services.TryAddScoped<ITourSettingsStore, TourSettingsStore>();
        services.TryAddScoped<ITourSettingsQuery, TourSettingsQuery>();
    }
}
