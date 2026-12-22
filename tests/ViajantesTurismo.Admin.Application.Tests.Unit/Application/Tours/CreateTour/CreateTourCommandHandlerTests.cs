using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours.CreateTour;

public sealed class CreateTourCommandHandlerTests
{
    [Fact]
    public async Task Handle_persists_the_created_tour()
    {
        var tourStore = new FakeTourStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateTourCommandHandler(tourStore, unitOfWork);
        var command = TourCommandFactory.Create("EUR");

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
        var actualValue = await tourStore.GetById(result.Value, CancellationToken.None);
        var storedTour = actualValue.ShouldNotBeNull();
        storedTour.Id.ShouldBe(result.Value);
        storedTour.Identifier.ShouldBe(command.Identifier);
        storedTour.Name.ShouldBe(command.Name);
    }
}
