using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours.CreateTour;

public sealed class CreateTourDuplicateIdentifierTests
{
    [Fact]
    public async Task A_second_tour_with_an_identifier_already_in_use_is_refused_and_not_saved()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateTourCommandHandler(tourStore, unitOfWork);
        var first = await handler.Handle(
            new CreateTourCommand(Guid.CreateVersion7(), "andes-2026", "Andes 2026", new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 20), 1_500m, 250m, 100m, 180m, "EUR", ["Guide"], 4, 12),
            TestContext.Current.CancellationToken);
        var duplicate = new CreateTourCommand(Guid.CreateVersion7(), "andes-2026", "Andes again", new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 20), 1_600m, 250m, 100m, 180m, "EUR", ["Guide"], 4, 12);

        // Act
        var result = await handler.Handle(duplicate, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        result.ShouldBe(TourErrors.IdentifierAlreadyExists().ConvertError<Guid>());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }
}
