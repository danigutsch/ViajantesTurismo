using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.UnitTests.Application.Tours;

public sealed class TourCommandHandlerMissingTourTests
{
    [Fact]
    public async Task Updating_an_unknown_tour_is_not_found_and_persists_nothing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateTourCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            TourCommandFactory.Update(Guid.CreateVersion7(), 1_500m, "EUR"), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(TourErrors.TourNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Retiring_an_unknown_tour_is_not_found_and_persists_nothing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteTourCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            new DeleteTourCommand(Guid.CreateVersion7(), "admin-subject", DateTimeOffset.UnixEpoch),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(TourErrors.TourNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Retried_create_command_returns_the_tour_it_already_created_without_a_second_save()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateTourCommandHandler(tourStore, unitOfWork);
        var command = TourCommandFactory.Create("EUR");
        var first = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Act
        var retried = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retried.IsSuccess.ShouldBeTrue();
        retried.Value.ShouldBe(command.TourId);
        retried.Value.ShouldBe(first.Value);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }
}
