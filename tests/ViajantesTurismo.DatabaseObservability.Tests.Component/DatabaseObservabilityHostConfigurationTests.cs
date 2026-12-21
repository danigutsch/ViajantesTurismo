using SharedKernel.Testing;

namespace ViajantesTurismo.DatabaseObservability.Tests.Component;

[Trait(TestTraitNames.ScopeName, "component")]
public sealed class DatabaseObservabilityHostConfigurationTests
{
    [Fact]
    public void Configure_does_not_register_monitoring_when_disabled()
    {
        // Arrange
        var host = MonitoringHostScenario.Disabled();

        // Act
        host.Configure();
        var monitoringRegistrations = host.MonitoringRegistrations();

        // Assert
        monitoringRegistrations.ShouldBeEmpty();
    }

    [Fact]
    public void Configure_does_not_register_monitoring_when_the_enabled_option_is_absent()
    {
        // Arrange
        var host = MonitoringHostScenario.WithoutSettings();

        // Act
        host.Configure();
        var monitoringRegistrations = host.MonitoringRegistrations();

        // Assert
        monitoringRegistrations.ShouldBeEmpty();
    }

    [Fact]
    public void Configure_rejects_enabled_monitoring_without_dedicated_connection_strings()
    {
        // Arrange
        var host = MonitoringHostScenario.EnabledWithoutConnectionStrings();
        Action configure = host.Configure;

        // Act
        var exception = configure.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("dedicated Admin and Catalog connection strings", StringComparison.Ordinal);
    }

    [Fact]
    public void Configure_rejects_enabled_monitoring_without_a_catalog_connection_string()
    {
        // Arrange
        var host = MonitoringHostScenario.EnabledWithoutConnectionStrings().WithAdminConnectionString();
        Action configure = host.Configure;

        // Act
        var exception = configure.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("dedicated Admin and Catalog connection strings", StringComparison.Ordinal);
    }

    [Fact]
    public void Configure_registers_one_monitor_for_dedicated_connection_strings()
    {
        // Arrange
        var host = MonitoringHostScenario.EnabledWithDedicatedConnectionStrings();

        // Act
        host.Configure();
        var monitoringRegistrations = host.MonitoringRegistrations();

        // Assert
        monitoringRegistrations.ShouldHaveSingleItem();
    }

    [Fact]
    public void Configure_preserves_bounded_monitoring_options()
    {
        // Arrange
        var host = MonitoringHostScenario.EnabledWithDedicatedConnectionStrings().WithPollingInterval("00:00:59");
        Action configure = host.Configure;

        // Act
        var exception = configure.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("invalid polling interval", StringComparison.Ordinal);
    }

    [Fact]
    public void Configure_rejects_a_zero_command_timeout()
    {
        // Arrange
        var host = MonitoringHostScenario.EnabledWithDedicatedConnectionStrings().WithCommandTimeout("00:00:00");
        Action configure = host.Configure;

        // Act
        var exception = configure.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("command timeout", StringComparison.Ordinal);
    }
}
