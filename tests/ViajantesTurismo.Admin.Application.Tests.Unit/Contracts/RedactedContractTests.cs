namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class RedactedContractTests
{
    [Theory]
    [MemberData(nameof(RedactedContractExamples.All), MemberType = typeof(RedactedContractExamples))]
    public void Sensitive_contract_prints_only_its_name(object contract, string expectedText)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(contract);

        // Act
        var text = contract.ToString();

        // Assert
        text.ShouldBe(expectedText);
    }
}
