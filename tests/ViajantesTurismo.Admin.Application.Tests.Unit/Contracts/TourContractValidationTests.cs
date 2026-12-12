using System.ComponentModel.DataAnnotations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

public sealed class TourContractValidationTests
{
    private static readonly DateTime Start = new(2031, 5, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(ContractConstants.MinimumTourDurationDays - 1)]
    [InlineData(ContractConstants.MinimumTourDurationDays)]
    public void New_tour_that_is_not_longer_than_the_minimum_duration_is_rejected_on_both_dates(int days)
    {
        // Arrange
        var tour = DtoBuilders.BuildCreateTourDto(startDate: Start, endDate: Start.AddDays(days));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(tour, new ValidationContext(tour), results, validateAllProperties: true);

        // Assert
        valid.ShouldBeFalse();
        var result = results.ShouldHaveSingleItem();
        result.MemberNames.ShouldBe([nameof(CreateTourDto.StartDate), nameof(CreateTourDto.EndDate)]);
        result.ErrorMessage.ShouldBe(
            $"The tour must be at least {ContractConstants.MinimumTourDurationDays} days long. "
            + $"End date must be more than {ContractConstants.MinimumTourDurationDays} days after start date.");
    }

    [Fact]
    public void New_tour_one_day_longer_than_the_minimum_duration_is_accepted()
    {
        // Arrange
        var tour = DtoBuilders.BuildCreateTourDto(
            startDate: Start, endDate: Start.AddDays(ContractConstants.MinimumTourDurationDays + 1));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(tour, new ValidationContext(tour), results, validateAllProperties: true);

        // Assert
        valid.ShouldBeTrue();
        results.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ContractConstants.MinimumTourDurationDays - 1)]
    [InlineData(ContractConstants.MinimumTourDurationDays)]
    public void Revised_tour_that_is_not_longer_than_the_minimum_duration_is_rejected_on_both_dates(int days)
    {
        // Arrange
        var tour = DtoBuilders.BuildUpdateTourDto(startDate: Start, endDate: Start.AddDays(days));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(tour, new ValidationContext(tour), results, validateAllProperties: true);

        // Assert
        valid.ShouldBeFalse();
        results.ShouldHaveSingleItem().MemberNames
            .ShouldBe([nameof(UpdateTourDto.StartDate), nameof(UpdateTourDto.EndDate)]);
    }

    [Fact]
    public void Revised_tour_one_day_longer_than_the_minimum_duration_is_accepted()
    {
        // Arrange
        var tour = DtoBuilders.BuildUpdateTourDto(
            startDate: Start, endDate: Start.AddDays(ContractConstants.MinimumTourDurationDays + 1));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(tour, new ValidationContext(tour), results, validateAllProperties: true);

        // Assert
        valid.ShouldBeTrue();
        results.ShouldBeEmpty();
    }
}
