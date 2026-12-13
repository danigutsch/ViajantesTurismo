using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Bookings.Contracts;

public sealed class BookingRequestContractValidationTests
{
    [Theory]
    [InlineData(RoomTypeDto.SingleOccupancy, BikeTypeDto.Regular, true, BikeTypeDto.EBike, nameof(UpdateBookingDetailsDto.CompanionCustomerId))]
    [InlineData(RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, true, null, nameof(UpdateBookingDetailsDto.CompanionBikeType))]
    [InlineData(RoomTypeDto.DoubleOccupancy, BikeTypeDto.None, false, null, nameof(UpdateBookingDetailsDto.PrincipalBikeType))]
    [InlineData(RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, true, BikeTypeDto.None, nameof(UpdateBookingDetailsDto.CompanionBikeType))]
    public void Booking_details_that_break_one_rule_are_rejected_on_the_offending_member(
        RoomTypeDto roomType,
        BikeTypeDto principalBikeType,
        bool hasCompanion,
        BikeTypeDto? companionBikeType,
        string expectedMember)
    {
        // Arrange
        var details = DtoBuilders.BuildUpdateBookingDetailsDto(
            roomType, principalBikeType, hasCompanion ? Guid.CreateVersion7() : null, companionBikeType);

        // Act
        var results = details.Validate(new ValidationContext(details)).ToArray();

        // Assert
        results.ShouldHaveSingleItem().MemberNames.ShouldBe([expectedMember]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Booking_details_with_a_consistent_room_and_bikes_are_accepted(bool hasCompanion)
    {
        // Arrange
        var details = DtoBuilders.BuildUpdateBookingDetailsDto(
            RoomTypeDto.DoubleOccupancy,
            BikeTypeDto.EBike,
            hasCompanion ? Guid.CreateVersion7() : null,
            hasCompanion ? BikeTypeDto.Regular : null);

        // Act
        var results = details.Validate(new ValidationContext(details)).ToArray();

        // Assert
        results.ShouldBeEmpty();
    }

    [Fact]
    public void Discount_with_an_allowed_percentage_and_a_long_enough_reason_is_accepted()
    {
        // Arrange
        var reason = new string('r', ContractConstants.MinDiscountReasonLength);

        // Act
        var results = DiscountValidation.Validate(
                DiscountTypeDto.Percentage,
                ContractConstants.MaxDiscountPercentage,
                reason,
                ContractConstants.MaxDiscountPercentage,
                ContractConstants.MinDiscountReasonLength,
                "DiscountAmount",
                "DiscountReason")
            .ToArray();

        // Assert
        results.ShouldBeEmpty();
    }

    [Fact]
    public void New_booking_request_round_trips_its_companion_and_notes()
    {
        // Arrange
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var request = DtoBuilders.BuildCreateBookingDto(
            companionCustomerId: Guid.CreateVersion7(), companionBikeType: BikeTypeDto.EBike, notes: "Window seats please");

        // Act
        var json = JsonSerializer.SerializeToElement(request, options);
        var restored = json.Deserialize<CreateBookingDto>(options);

        // Assert
        json.GetProperty("companionCustomerId").GetGuid().ShouldBe(request.CompanionCustomerId.ShouldNotBeNull());
        json.GetProperty("notes").GetString().ShouldBe("Window seats please");
        restored.ShouldBe(request);
    }
}
