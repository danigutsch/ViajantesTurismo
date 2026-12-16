using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class AdminEntityIdentityEqualityTests
{
    [Fact]
    public void Customer_identity_equality_matches_existing_entity_semantics()
    {
        // Arrange
        var first = EntityIdTestData.CreateCustomer();
        var second = EntityIdTestData.CreateCustomer();
        var different = EntityIdTestData.CreateCustomer();

        // Act
        first.ShouldHaveGeneratedIdentitySemantics(second, different);
    }

    [Fact]
    public void Tour_identity_equality_matches_existing_entity_semantics()
    {
        // Arrange
        var first = EntityBuilders.BuildTour();
        var second = EntityBuilders.BuildTour();
        var different = EntityBuilders.BuildTour();

        // Act
        first.ShouldHaveGeneratedIdentitySemantics(second, different);
    }

    [Fact]
    public void Booking_identity_equality_matches_existing_entity_semantics()
    {
        // Arrange
        var first = BookingDomainTestDataFactory.CreateSingleBooking();
        var second = BookingDomainTestDataFactory.CreateSingleBooking();
        var different = BookingDomainTestDataFactory.CreateSingleBooking();

        // Act
        first.ShouldHaveGeneratedIdentitySemantics(second, different);
    }
}
