using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class TourDomainEventTests
{
    [Fact]
    public void Create_records_tour_created_domain_event()
    {
        var tour = EntityBuilders.BuildTour(new TourOptions(Identifier: "andes-2026", Name: "Andes 2026"));

        var domainEvent = tour.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<TourCreatedDomainEvent>();

        domainEvent.TourId.ShouldBe(tour.Id);
        domainEvent.Identifier.ShouldBe(tour.Identifier);
        domainEvent.Name.ShouldBe(tour.Name);
    }

    [Fact]
    public void ClearDomainEvents_removes_recorded_domain_events()
    {
        var tour = EntityBuilders.BuildTour();

        tour.ClearDomainEvents();

        tour.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Create_rejects_an_explicitly_empty_tour_identifier()
    {
        // Arrange
        var definition = new TourDefinition(
            "andes-2026", "Andes 2026",
            new TourScheduleDefinition(new DateOnly(2028, 5, 8), new DateOnly(2028, 5, 18)),
            new TourPricingDefinition(150m, 20m, 10m, 30m, Currency.Eur),
            new TourCapacityDefinition(1, 8), ["Hotel"]);

        // Act
        var result = Tour.Create(Guid.Empty, definition);

        // Assert
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.ContainsKey("id").ShouldBeTrue();
    }
}
