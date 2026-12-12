using System.ComponentModel.DataAnnotations;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingFormModelValidationTests
{
    [Fact]
    public void A_complete_booking_has_no_validation_errors()
    {
        // Arrange
        var model = new BookingFormModel
        {
            TourId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            PrincipalBikeType = BikeTypeDto.Regular
        };

        // Act
        var results = model.Validate(new ValidationContext(model)).ToArray();

        // Assert
        results.ShouldBeEmpty();
    }

    [Fact]
    public void An_empty_booking_names_every_missing_choice()
    {
        // Arrange
        var model = new BookingFormModel();

        // Act
        var results = model.Validate(new ValidationContext(model)).ToArray();

        // Assert
        var members = results.SelectMany(result => result.MemberNames).ToArray();
        members.ShouldBe([nameof(BookingFormModel.TourId), nameof(BookingFormModel.CustomerId), nameof(BookingFormModel.PrincipalBikeType)]);
        results.Select(result => result.ErrorMessage).Take(2).ToArray().ShouldBe(["Tour is required", "Customer is required"]);
    }

    [Fact]
    public void A_single_room_cannot_keep_a_companion()
    {
        // Arrange
        var model = new BookingFormModel
        {
            TourId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            PrincipalBikeType = BikeTypeDto.Regular,
            RoomType = RoomTypeDto.SingleOccupancy,
            CompanionId = Guid.NewGuid(),
            CompanionBikeType = BikeTypeDto.Regular
        };

        // Act
        var results = model.Validate(new ValidationContext(model)).ToArray();

        // Assert
        results.ShouldHaveSingleItem().MemberNames.ShouldBe([nameof(BookingFormModel.CompanionId)]);
    }

    [Fact]
    public void A_companion_bike_cannot_be_left_at_none()
    {
        // Arrange
        var model = new BookingFormModel
        {
            TourId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            PrincipalBikeType = BikeTypeDto.Regular,
            CompanionId = Guid.NewGuid(),
            CompanionBikeType = BikeTypeDto.None
        };

        // Act
        var results = model.Validate(new ValidationContext(model)).ToArray();

        // Assert
        results.ShouldNotBeEmpty();
        results.SelectMany(result => result.MemberNames).Distinct().ToArray().ShouldBe([nameof(BookingFormModel.CompanionBikeType)]);
    }

    [Theory]
    [InlineData(DiscountTypeDto.Percentage, 150, "Valid reason for the discount", nameof(BookingFormModel.DiscountAmount))]
    [InlineData(DiscountTypeDto.Absolute, 50, "", nameof(BookingFormModel.DiscountReason))]
    public void An_unusable_discount_is_rejected_on_its_field(DiscountTypeDto discountType, int amount, string reason, string expectedMember)
    {
        // Arrange
        var model = new BookingFormModel
        {
            TourId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            PrincipalBikeType = BikeTypeDto.Regular,
            DiscountType = discountType,
            DiscountAmount = amount,
            DiscountReason = reason
        };

        // Act
        var results = model.Validate(new ValidationContext(model)).ToArray();

        // Assert
        results.ShouldNotBeEmpty();
        results.SelectMany(result => result.MemberNames).Distinct().ToArray().ShouldBe([expectedMember]);
    }
}
