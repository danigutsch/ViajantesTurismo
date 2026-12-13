using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours;

/// <summary>Protects the check that no two tours store the same identifier.</summary>
public sealed class TourIdentifierCommandHandlerTests
{
    [Theory]
    [InlineData("andes-2026")]
    [InlineData("  andes-2026 ")]
    public async Task Creating_a_tour_refuses_an_identifier_that_is_stored_already(string identifier)
    {
        // Arrange
        var tourStore = new FakeTourStore();
        tourStore.Add(EntityBuilders.BuildTour(new TourOptions(Identifier: "andes-2026")));
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateTourCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(TourCommandFactory.Create("EUR") with
        {
            Identifier = identifier
        }, CancellationToken.None);

        // Assert
        result.ErrorDetails.ShouldBe(TourErrors.IdentifierAlreadyExists().ErrorDetails);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("andes-2026")]
    [InlineData("  andes-2026 ")]
    public async Task Updating_a_tour_refuses_the_stored_identifier_of_another_tour(string identifier)
    {
        // Arrange
        var tourStore = new FakeTourStore();
        tourStore.Add(EntityBuilders.BuildTour(new TourOptions(Identifier: "andes-2026")));
        var tour = EntityBuilders.BuildTour(new TourOptions(Identifier: "andes-2027"));
        tourStore.Add(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateTourCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(
            TourCommandFactory.Update(tour.Id, tour.Pricing.BasePrice, "EUR") with
            {
                Identifier = identifier
            }, CancellationToken.None);

        // Assert
        result.ErrorDetails.ShouldBe(TourErrors.IdentifierAlreadyExists().ErrorDetails);
        tour.Identifier.ShouldBe("andes-2027");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
