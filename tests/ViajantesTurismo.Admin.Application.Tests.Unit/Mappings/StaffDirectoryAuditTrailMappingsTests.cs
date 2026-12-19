using ViajantesTurismo.Admin.Application.Mappings;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Mappings;

public sealed class StaffDirectoryAuditTrailMappingsTests
{
    [Fact]
    public void A_missing_change_is_refused_before_an_audit_entry_is_built()
    {
        // Arrange
        Action map = () => _ = StaffDirectoryAuditTrailMappings.Map(null!, DateTimeOffset.UnixEpoch);

        // Act
        var exception = map.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("domainEvent");
    }
}
