using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class CustomerPersonalInfoRequiredFieldTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [Theory]
    [InlineData(" ", "Brazilian", "Student", "Gender")]
    [InlineData("Female", " ", "Student", "Nationality")]
    [InlineData("Female", "Brazilian", " ", "Occupation")]
    [InlineData("Female", "Brazilian", "overlong", "Occupation")]
    [InlineData("overlong", "Brazilian", "Student", "Gender")]
    [InlineData("Female", "overlong", "Student", "Nationality")]
    public void Personal_information_needs_a_gender_a_nationality_and_an_occupation_of_bounded_length(
        string gender, string nationality, string occupation, string expectedField)
    {
        // Arrange
        var overlong = new string('x', 300);
        var birthDate = new DateOnly(1990, 5, 17);

        // Act
        var result = PersonalInfo.Create(
            "Ana", "Silva",
            gender == "overlong" ? overlong : gender,
            birthDate,
            nationality == "overlong" ? overlong : nationality,
            occupation == "overlong" ? overlong : occupation,
            Today);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }
}
