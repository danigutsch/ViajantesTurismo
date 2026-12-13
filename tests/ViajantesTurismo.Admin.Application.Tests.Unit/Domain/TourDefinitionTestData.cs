using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Builds tour definitions for revision tests.</summary>
internal static class TourDefinitionTestData
{
    /// <summary>Returns the definition that describes the tour as it currently stands.</summary>
    public static TourDefinition CurrentDefinition(Tour tour) => new(
        tour.Identifier,
        tour.Name,
        new TourScheduleDefinition(tour.Schedule.StartDate, tour.Schedule.EndDate),
        new TourPricingDefinition(tour.Pricing.BasePrice, tour.Pricing.SingleRoomSupplementPrice, tour.Pricing.RegularBikePrice,
            tour.Pricing.EBikePrice, tour.Pricing.Currency),
        new TourCapacityDefinition(tour.Capacity.MinCustomers, tour.Capacity.MaxCustomers),
        tour.IncludedServices);
}
