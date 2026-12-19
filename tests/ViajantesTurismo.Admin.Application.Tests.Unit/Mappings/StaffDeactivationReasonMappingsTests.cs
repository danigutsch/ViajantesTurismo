using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Mappings;

public sealed class StaffDeactivationReasonMappingsTests
{
    [Theory]
    [InlineData(StaffDeactivationReasonDto.None, StaffDeactivationReason.None)]
    [InlineData(StaffDeactivationReasonDto.LeftTheCompany, StaffDeactivationReason.LeftTheCompany)]
    [InlineData(StaffDeactivationReasonDto.ChangedResponsibilities, StaffDeactivationReason.ChangedResponsibilities)]
    [InlineData(StaffDeactivationReasonDto.SecurityConcern, StaffDeactivationReason.SecurityConcern)]
    [InlineData(StaffDeactivationReasonDto.Other, StaffDeactivationReason.Other)]
    public void Every_contract_reason_maps_to_the_domain_reason_of_the_same_name(StaffDeactivationReasonDto contract, StaffDeactivationReason expected)
    {
        // Act
        var mapped = StaffDeactivationReasonMappings.Map(contract);

        // Assert
        mapped.ShouldBe(expected);
        mapped.ToString().ShouldBe(contract.ToString());
    }

    [Fact]
    public void A_reason_outside_the_contract_is_not_mapped()
    {
        // Arrange
        Action map = () => _ = StaffDeactivationReasonMappings.Map((StaffDeactivationReasonDto)99);

        // Act
        var exception = map.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe("value");
        exception.Message.ShouldContain("Unknown staff deactivation reason.", StringComparison.Ordinal);
    }
}
