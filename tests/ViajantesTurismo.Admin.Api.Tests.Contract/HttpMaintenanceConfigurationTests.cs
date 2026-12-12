using SharedKernel.Testing;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

[TestScope(TestScope.Component)]
public sealed class HttpMaintenanceConfigurationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("true", true)]
    [InlineData(" TRUE ", true)]
    public void The_maintenance_switch_is_off_unless_it_is_configured_as_true(string? configured, bool expected)
    {
        // Arrange
        var value = configured;

        // Act
        var enabled = HttpMaintenanceConfiguration.IsEnabled(value);

        // Assert
        enabled.ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("yes")]
    [InlineData("1")]
    public void A_maintenance_switch_that_is_not_a_boolean_is_refused_instead_of_being_read_as_off(string configured)
    {
        // Arrange
        Action read = () => HttpMaintenanceConfiguration.IsEnabled(configured);

        // Act
        var exception = read.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Configuration setting 'Maintenance:Enabled' must be true or false.");
    }

    [Fact]
    public void The_environment_variable_names_the_same_setting_as_the_configuration_key()
    {
        // Arrange
        const string environmentVariable = HttpMaintenanceConfiguration.EnabledEnvironmentVariable;

        // Act
        var key = environmentVariable.Replace("__", ":", StringComparison.Ordinal);

        // Assert
        key.ShouldBe(HttpMaintenanceConfiguration.EnabledKey);
    }
}
