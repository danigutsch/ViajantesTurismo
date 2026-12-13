using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Checks the parts a customer address must have and the field names that its errors use.</summary>
public sealed class AddressDefinitionTests
{
    private static readonly AddressDefinition Valid = new("123 Main St", "Apt 5B", "Downtown", "10001", "New York", "NY", "US");

    [Fact]
    public void A_blank_address_reports_every_required_part_under_its_customer_field_name()
    {
        // Arrange
        var definition = new AddressDefinition(null, null, null, " ", "", "\t", null);

        // Act
        var result = definition.ToPostalAddress();

        // Assert
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Select(error => (error.Key, error.Value.ShouldHaveSingleItem())).ShouldBeEquivalentTo(
            ("Street", "Street is required."),
            ("PostalCode", "Postal code is required."),
            ("City", "City is required."),
            ("Country", "Country must be a valid ISO 3166-1 alpha-2 code."),
            ("Neighborhood", "Neighborhood is required."),
            ("State", "State is required."));
    }

    [Fact]
    public void A_missing_neighborhood_and_state_are_refused_when_every_other_part_is_valid()
    {
        // Arrange
        var definition = Valid with
        {
            Neighborhood = null,
            State = " "
        };

        // Act
        var result = definition.ToPostalAddress();

        // Assert
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBeEquivalentTo("Neighborhood", "State");
    }

    [Fact]
    public void Refused_text_is_not_also_reported_as_missing()
    {
        // Arrange
        var definition = Valid with
        {
            Neighborhood = "\uD800",
            State = new string('F', 129)
        };

        // Act
        var result = definition.ToPostalAddress();

        // Assert
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors["Neighborhood"].ShouldBe(["Neighborhood is not valid text."]);
        errors["State"].ShouldBe(["State cannot exceed 128 characters."]);
    }

    [Fact]
    public void The_printed_address_holds_no_personal_data()
    {
        // Act
        var text = Valid.ToPostalAddress().Value.ToString();

        // Assert
        text.ShouldBe("PostalAddress [redacted]");
    }
}
