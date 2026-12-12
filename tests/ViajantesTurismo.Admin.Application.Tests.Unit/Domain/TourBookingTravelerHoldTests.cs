using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Covers who travels on a booking and the refusal to change them while a document of the booking is held.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TourBookingTravelerHoldTests
{
    [Fact]
    public void A_booking_names_its_principal_traveler_and_then_its_companion()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var single = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var couple = BookingTestHelpers.AddDoubleCustomerBooking(tour, null).Value;

        // Act
        var singleTravelers = tour.GetBookingTravelerCustomerIds(single.Id);
        var coupleTravelers = tour.GetBookingTravelerCustomerIds(couple.Id);
        var unknown = tour.GetBookingTravelerCustomerIds(Guid.CreateVersion7());

        // Assert
        singleTravelers.ShouldBe([single.PrincipalCustomer.CustomerId]);
        coupleTravelers.ShouldBe([couple.PrincipalCustomer.CustomerId, couple.CompanionCustomer.ShouldNotBeNull().CustomerId]);
        unknown.ShouldBeEmpty();
    }

    [Fact]
    public void Only_a_different_companion_changes_the_travelers_of_a_booking()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var single = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var couple = BookingTestHelpers.AddDoubleCustomerBooking(tour, null).Value;
        var companionId = couple.CompanionCustomer.ShouldNotBeNull().CustomerId;

        // Act
        var keepsNone = tour.ChangesBookingTravelers(single.Id, null);
        var adds = tour.ChangesBookingTravelers(single.Id, Guid.CreateVersion7());
        var keeps = tour.ChangesBookingTravelers(couple.Id, companionId);
        var replaces = tour.ChangesBookingTravelers(couple.Id, Guid.CreateVersion7());
        var removes = tour.ChangesBookingTravelers(couple.Id, null);
        var unknown = tour.ChangesBookingTravelers(Guid.CreateVersion7(), null);

        // Assert
        keepsNone.ShouldBeFalse();
        adds.ShouldBeTrue();
        keeps.ShouldBeFalse();
        replaces.ShouldBeTrue();
        removes.ShouldBeTrue();
        unknown.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_held_document_refuses_removing_or_replacing_the_companion(bool replace)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddDoubleCustomerBooking(tour, null).Value;
        var companionId = booking.CompanionCustomer.ShouldNotBeNull().CustomerId;
        Guid? proposed = replace ? Guid.CreateVersion7() : null;
        BikeType? proposedBike = replace ? BikeType.Regular : null;

        // Act
        var result = tour.UpdateBookingDetails(
            booking.Id, RoomType.DoubleOccupancy, BikeType.Regular, proposed, proposedBike, documentsUnderHold: true);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldContain("disposition hold", StringComparison.Ordinal);
        booking.CompanionCustomer.ShouldNotBeNull().CustomerId.ShouldBe(companionId);
    }

    [Fact]
    public void A_held_document_refuses_adding_a_companion()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;

        // Act
        var result = tour.UpdateBookingDetails(
            booking.Id, RoomType.DoubleOccupancy, BikeType.Regular, Guid.CreateVersion7(), BikeType.Regular, documentsUnderHold: true);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        booking.CompanionCustomer.ShouldBeNull();
    }

    [Fact]
    public void A_held_document_allows_an_update_that_keeps_the_travelers()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddDoubleCustomerBooking(tour, null).Value;
        var companionId = booking.CompanionCustomer.ShouldNotBeNull().CustomerId;

        // Act
        var result = tour.UpdateBookingDetails(
            booking.Id, RoomType.DoubleOccupancy, BikeType.EBike, companionId, BikeType.EBike, documentsUnderHold: true);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.EBike);
        booking.CompanionCustomer.ShouldNotBeNull().CustomerId.ShouldBe(companionId);
    }

    [Fact]
    public void Without_a_held_document_the_companion_can_be_removed()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddDoubleCustomerBooking(tour, null).Value;

        // Act
        var result = tour.UpdateBookingDetails(booking.Id, RoomType.DoubleOccupancy, BikeType.Regular, null, null);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.CompanionCustomer.ShouldBeNull();
    }
}
