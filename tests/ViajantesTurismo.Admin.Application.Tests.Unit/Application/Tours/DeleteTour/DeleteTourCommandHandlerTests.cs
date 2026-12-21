using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Domain.Tours;
using TestTraits = ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.TestTraits;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours.DeleteTour;

/// <summary>Checks retirement eligibility and the retained Tour record.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
public sealed class DeleteTourCommandHandlerTests
{
    private static readonly DateTimeOffset RequestedAt = new(2026, 11, 19, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Retirement_preserves_the_tour_record()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = StoredTourScenario.WithoutBookings();
        var handler = new DeleteTourCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(new DeleteTourCommand(scenario.Tour.Id, Guid.CreateVersion7(), "admin-subject", RequestedAt), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var retained = await scenario.Tours.GetById(scenario.Tour.Id, ct);
        retained.ShouldBeSameAs(scenario.Tour);
        scenario.Tour.RetiredAt.ShouldBe(RequestedAt);
        scenario.Tour.RetirementId.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retirement_conflicts_with_an_active_booking(bool confirmed)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = confirmed ? StoredTourScenario.WithConfirmedBooking() : StoredTourScenario.WithPendingBooking();
        var handler = new DeleteTourCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(new DeleteTourCommand(scenario.Tour.Id, Guid.CreateVersion7(), "admin-subject", RequestedAt), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        scenario.Tour.IsRetired.ShouldBeFalse();
    }

    [Fact]
    public async Task A_second_retirement_conflicts_and_keeps_the_original_marker()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = StoredTourScenario.WithoutBookings();
        var handler = new DeleteTourCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var first = await handler.Handle(new DeleteTourCommand(scenario.Tour.Id, Guid.CreateVersion7(), "original-actor", RequestedAt), ct);
        var marker = scenario.Tour.RetirementId;
        var second = await handler.Handle(new DeleteTourCommand(scenario.Tour.Id, Guid.CreateVersion7(), "another-actor", RequestedAt.AddMinutes(1)), ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.ShouldBe(TourErrors.TourIsRetired());
        scenario.Tour.RetirementId.ShouldBe(marker);
        scenario.Tour.RetiredAt.ShouldBe(RequestedAt);
        var retirement = scenario.Tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldHaveSingleItem();
        retirement.RetirementId.ShouldBe(marker);
        retirement.ActorId.ShouldBe("original-actor");
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }
}
