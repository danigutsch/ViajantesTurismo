using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

public sealed class StaffRoleMappingsTests
{
    [Theory]
    [InlineData(StaffRole.None, StaffRoleDto.None)]
    [InlineData(StaffRole.Admin, StaffRoleDto.Admin)]
    [InlineData(StaffRole.Operator, StaffRoleDto.Operator)]
    [InlineData(StaffRole.Reader, StaffRoleDto.Reader)]
    public void Every_role_maps_to_its_contract_label_and_back(StaffRole role, StaffRoleDto dto)
    {
        // Act
        var toDto = StaffRoleMappings.Map(role);
        var toDomain = StaffRoleMappings.Map(dto);

        // Assert
        toDto.ShouldBe(dto);
        toDomain.ShouldBe(role);
    }

    [Fact]
    public void An_undefined_role_is_never_mapped()
    {
        // Arrange
        var domainRole = (StaffRole)42;
        var contractRole = (StaffRoleDto)42;

        // Act
        Action fromDomain = () => { _ = StaffRoleMappings.Map(domainRole); };
        Action fromContract = () => { _ = StaffRoleMappings.Map(contractRole); };

        // Assert
        fromDomain.ShouldThrow<ArgumentOutOfRangeException>().Message.ShouldContain("Unknown staff role.", StringComparison.Ordinal);
        fromContract.ShouldThrow<ArgumentOutOfRangeException>().Message.ShouldContain("Unknown staff role.", StringComparison.Ordinal);
    }

    [Fact]
    public void The_contract_and_the_domain_list_the_same_role_names()
    {
        // Arrange
        var domain = Enum.GetNames<StaffRole>();

        // Act
        var contract = Enum.GetNames<StaffRoleDto>();

        // Assert
        contract.ShouldBe(domain);
    }
}
