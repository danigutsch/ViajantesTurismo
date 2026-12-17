using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class CustomerMalformedTextTests
{
    private const string LoneSurrogate = "bad\uD800text";
    private static readonly DateOnly Today = new(2026, 11, 28);
    private static readonly DateOnly BirthDate = new(1990, 5, 17);

    [Theory]
    [InlineData("FirstName")]
    [InlineData("LastName")]
    [InlineData("Gender")]
    [InlineData("Nationality")]
    [InlineData("Occupation")]
    public void Personal_information_with_malformed_text_is_rejected_instead_of_throwing(string field)
    {
        // Arrange
        // Act
        var result = PersonalInfo.Create(
            string.Equals(field, "FirstName", StringComparison.Ordinal) ? LoneSurrogate : "Ana",
            string.Equals(field, "LastName", StringComparison.Ordinal) ? LoneSurrogate : "Silva",
            string.Equals(field, "Gender", StringComparison.Ordinal) ? LoneSurrogate : "Female",
            BirthDate,
            string.Equals(field, "Nationality", StringComparison.Ordinal) ? LoneSurrogate : "Brazilian",
            string.Equals(field, "Occupation", StringComparison.Ordinal) ? LoneSurrogate : "Student",
            Today);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    [Theory]
    [InlineData("NationalId")]
    [InlineData("IdNationality")]
    public void Identification_with_malformed_text_is_rejected_instead_of_throwing(string field)
    {
        // Act
        var result = IdentificationInfo.Create(
            string.Equals(field, "NationalId", StringComparison.Ordinal) ? LoneSurrogate : "123456789",
            string.Equals(field, "IdNationality", StringComparison.Ordinal) ? LoneSurrogate : "Brazilian");

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("Mobile")]
    [InlineData("Instagram")]
    [InlineData("Facebook")]
    public void Contact_information_with_malformed_text_is_rejected_instead_of_throwing(string field)
    {
        // Act
        var result = ContactInfo.Create(
            string.Equals(field, "Email", StringComparison.Ordinal) ? LoneSurrogate : "ana@example.com",
            string.Equals(field, "Mobile", StringComparison.Ordinal) ? LoneSurrogate : "+5511999999999",
            string.Equals(field, "Instagram", StringComparison.Ordinal) ? LoneSurrogate : "@ana",
            string.Equals(field, "Facebook", StringComparison.Ordinal) ? LoneSurrogate : "ana.silva");

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    [Theory]
    [InlineData("Name")]
    [InlineData("Mobile")]
    public void Emergency_contact_with_malformed_text_is_rejected_instead_of_throwing(string field)
    {
        // Act
        var result = EmergencyContact.Create(
            string.Equals(field, "Name", StringComparison.Ordinal) ? LoneSurrogate : "Maria Silva",
            string.Equals(field, "Mobile", StringComparison.Ordinal) ? LoneSurrogate : "+5511988888888");

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    [Theory]
    [InlineData("Allergies")]
    [InlineData("AdditionalInfo")]
    public void Medical_information_with_malformed_text_is_rejected_instead_of_throwing(string field)
    {
        // Act
        var result = MedicalInfo.Create(
            string.Equals(field, "Allergies", StringComparison.Ordinal) ? LoneSurrogate : "None",
            string.Equals(field, "AdditionalInfo", StringComparison.Ordinal) ? LoneSurrogate : "None");

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }
}
