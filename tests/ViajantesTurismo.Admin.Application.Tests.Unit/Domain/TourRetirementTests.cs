using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class TourRetirementTests
{
    private static readonly DateTimeOffset RetiredAt = new(2030, 1, 5, 14, 0, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Retiring_a_tour_records_the_retirement_in_UTC_and_raises_the_retired_event()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var retirementId = Guid.CreateVersion7();
        var actor = new string('a', TourRetirementAuditRecord.MaxActorIdLength);

        // Act
        var result = tour.Retire(retirementId, actor, RetiredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        tour.IsRetired.ShouldBeTrue();
        tour.RetirementId.ShouldBe(retirementId);
        tour.RetiredAt.ShouldBe(RetiredAt.ToUniversalTime());
        tour.RetiredAt.ShouldNotBeNull().Offset.ShouldBe(TimeSpan.Zero);
        var raised = tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldHaveSingleItem();
        raised.TourId.ShouldBe(tour.Id);
        raised.RetirementId.ShouldBe(retirementId);
        raised.ActorId.ShouldBe(actor);
        raised.RetiredAt.ShouldBe(RetiredAt.ToUniversalTime());
    }

    [Fact]
    public void A_repeated_retirement_is_already_created_and_a_different_one_finds_the_tour_retired()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var first = Guid.CreateVersion7();
        tour.Retire(first, "owner", RetiredAt).IsSuccess.ShouldBeTrue();

        // Act
        var repeated = tour.Retire(first, "owner", RetiredAt.AddDays(1));
        var different = tour.Retire(Guid.CreateVersion7(), "another", RetiredAt.AddDays(1));

        // Assert
        repeated.ErrorDetails.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
        different.ErrorDetails.ShouldBe(TourErrors.TourIsRetired().ErrorDetails);
        tour.RetirementId.ShouldBe(first);
        tour.RetiredAt.ShouldBe(RetiredAt.ToUniversalTime());
        tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldHaveSingleItem().ActorId.ShouldBe("owner");
    }

    [Theory]
    [InlineData("no-retirement-identifier", "retirementId")]
    [InlineData("blank-actor", "actor")]
    [InlineData("overlong-actor", "actor")]
    public void A_retirement_that_cannot_be_attributed_is_rejected(string invalid, string field)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var retirementId = invalid == "no-retirement-identifier" ? Guid.Empty : Guid.CreateVersion7();
        var actor = invalid switch
        {
            "blank-actor" => " ",
            "overlong-actor" => new string('a', TourRetirementAuditRecord.MaxActorIdLength + 1),
            _ => "owner"
        };

        // Act
        var result = tour.Retire(retirementId, actor, RetiredAt);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
        tour.IsRetired.ShouldBeFalse();
        tour.GetDomainEvents().OfType<TourRetiredDomainEvent>().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_tour_with_a_pending_or_confirmed_booking_cannot_be_retired(bool confirmed)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var confirmation = confirmed ? tour.ConfirmBooking(booking.Id) : Result.Ok();
        confirmation.IsSuccess.ShouldBeTrue();

        // Act
        var result = tour.Retire(Guid.CreateVersion7(), "owner", RetiredAt);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        tour.IsRetired.ShouldBeFalse();
    }

    [Fact]
    public void A_tour_whose_only_booking_was_cancelled_can_be_retired()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        tour.CancelBooking(booking.Id).IsSuccess.ShouldBeTrue();

        // Act
        var result = tour.Retire(Guid.CreateVersion7(), "owner", RetiredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        tour.IsRetired.ShouldBeTrue();
    }

    [Theory]
    [InlineData("revise")]
    [InlineData("add-booking")]
    [InlineData("confirm-booking")]
    public void A_retired_tour_accepts_no_revision_and_no_booking_activity(string command)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        tour.CancelBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tour.Retire(Guid.CreateVersion7(), "owner", RetiredAt).IsSuccess.ShouldBeTrue();
        var name = tour.Name;
        var bookings = tour.Bookings.Count;

        // Act
        var status = command switch
        {
            "revise" => tour.Revise(TourDefinitionTestData.CurrentDefinition(tour) with { Name = "Renamed after retirement" }).Status,
            "add-booking" => BookingTestHelpers.AddSingleCustomerBooking(tour).Status,
            "confirm-booking" => tour.ConfirmBooking(booking.Id).Status,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        // Assert
        status.ShouldBe(ResultStatus.Conflict);
        tour.Name.ShouldBe(name);
        tour.Bookings.Count.ShouldBe(bookings);
        booking.Status.ShouldBe(BookingStatus.Cancelled);
    }
}
