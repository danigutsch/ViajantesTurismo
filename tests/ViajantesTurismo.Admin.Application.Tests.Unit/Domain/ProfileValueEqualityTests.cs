using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Protects structural identity of validated profile and discount values.</summary>
public sealed class ProfileValueEqualityTests
{
    [Fact]
    public void Equivalent_contacts_share_value_identity_after_sanitization()
    {
        // Arrange
        var first = ContactInfo.Create(" Person@Example.com ", "+49 30 1234-567", null, null).Value;
        var second = ContactInfo.Create("person@example.com", "+49301234567", "", " ").Value;

        // Act
        var count = new HashSet<ContactInfo> { first, second }.Count;

        // Assert
        count.ShouldBe(1);
        first.Equals(second).ShouldBeTrue();
    }

    [Fact]
    public void Equivalent_addresses_share_value_identity()
    {
        // Arrange
        var first = new AddressDefinition("Street 1", null, "Center", "12345", "Berlin", "Berlin", "DE").ToPostalAddress().Value;
        var second = new AddressDefinition("Street 1", null, "Center", "12345", "Berlin", "Berlin", " de ").ToPostalAddress().Value;

        // Act
        var count = new HashSet<PostalAddress> { first, second }.Count;

        // Assert
        count.ShouldBe(1);
    }

    [Fact]
    public void Equivalent_discounts_share_identity_including_the_reason()
    {
        // Arrange
        var first = Discount.Create(DiscountType.Percentage, 10, "Early booking").Value;
        var same = Discount.Create(DiscountType.Percentage, 10, "Early booking").Value;
        var other = Discount.Create(DiscountType.Percentage, 10, "Loyal customer").Value;

        // Act
        var count = new HashSet<Discount> { first, same, other }.Count;

        // Assert
        count.ShouldBe(2);
    }
}
