using System.ComponentModel.DataAnnotations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

/// <summary>The outcome of validating a tour contract with its data annotations.</summary>
/// <param name="IsValid">Whether the contract was accepted.</param>
/// <param name="Results">The validation failures.</param>
internal sealed record TourContractValidationOutcome(bool IsValid, IReadOnlyList<ValidationResult> Results)
{
    /// <summary>Validates every property of a contract.</summary>
    /// <param name="contract">The contract.</param>
    /// <returns>The outcome.</returns>
    public static TourContractValidationOutcome Of(object contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(contract, new ValidationContext(contract), results, validateAllProperties: true);
        return new TourContractValidationOutcome(valid, results);
    }

    /// <summary>Asserts that the contract was accepted without any failure.</summary>
    public void ShouldBeAccepted()
    {
        IsValid.ShouldBeTrue();
        Results.ShouldBeEmpty();
    }

    /// <summary>Asserts that the contract was rejected once, on both its start and end date.</summary>
    /// <returns>The only failure.</returns>
    public ValidationResult ShouldBeRejectedOnBothDates()
    {
        IsValid.ShouldBeFalse();
        var result = Results.ShouldHaveSingleItem();
        result.MemberNames.ShouldBe([nameof(CreateTourDto.StartDate), nameof(CreateTourDto.EndDate)]);
        return result;
    }
}
