using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;

/// <summary>Protects the syntax and the check digit of US bank routing numbers.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class UsRoutingNumberTests
{
    [Theory]
    [InlineData("011000015")]
    [InlineData("021000021")]
    [InlineData("026009593")]
    [InlineData("121000248")]
    [InlineData("322271627")]
    public void A_routing_number_with_a_valid_prefix_and_check_digit_is_accepted(string value)
    {
        // Act
        var result = UsRoutingNumber.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
        result.Value.ToString().ShouldBe("UsRoutingNumber [redacted]");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("02100002")]
    [InlineData("0210000210")]
    [InlineData("021000022")]
    [InlineData("012000021")]
    [InlineData("02100002A")]
    [InlineData("021 000 021")]
    [InlineData("０21000021")]
    public void A_missing_mistyped_or_formatted_routing_number_is_refused_without_repeating_it(string? value)
    {
        // Act
        var result = UsRoutingNumber.Create(value);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The US routing number is not valid.");
    }

    [Theory]
    [InlineData("000000000")]
    [InlineData("130000006")]
    [InlineData("200000004")]
    [InlineData("330000000")]
    [InlineData("600000002")]
    [InlineData("730000008")]
    [InlineData("800000006")]
    public void A_prefix_that_no_bank_account_uses_is_refused_although_the_check_digit_matches(string value)
    {
        // Act
        var result = UsRoutingNumber.Create(value);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Routing_numbers_compare_by_value()
    {
        // Act
        var first = UsRoutingNumber.Create("021000021").Value;
        var same = UsRoutingNumber.Create("021000021").Value;
        var other = UsRoutingNumber.Create("026009593").Value;

        // Assert
        first.ShouldBe(same);
        first.ShouldNotBe(other);
    }
}
