using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraits.DocumentationCategory)]
public sealed class ConfigurationReferenceTests
{
    [Fact]
    public void Each_production_setting_has_one_row_in_the_settings_table_and_one_in_the_environment_variable_table()
    {
        // Arrange
        var reference = ConfigurationReference.Read();

        // Act
        var settings = reference.SettingKeys;
        var variables = reference.EnvironmentVariableKeys;

        // Assert
        settings.ShouldNotBeEmpty();
        settings.Distinct(StringComparer.Ordinal).ShouldBe(settings);
        variables.Distinct(StringComparer.Ordinal).ShouldBe(variables);
    }

    [Theory]
    [InlineData("`AllowedHosts`")]
    [InlineData("`Security:HostFiltering:AllowAnyHost`")]
    [InlineData("`Security:ForwardedHeaders:KnownProxies`")]
    [InlineData("`Security:ForwardedHeaders:DirectClientConnections`")]
    [InlineData("`ServiceDefaults:AllowedServiceSchemes`")]
    [InlineData("`Documents:DispositionHistory:Signing:KeyId`")]
    public void The_settings_a_deployment_must_set_before_a_service_starts_name_every_startup_rule(string expected)
    {
        // Arrange
        var reference = ConfigurationReference.Read();

        // Act
        var required = reference.RequiredSettings;

        // Assert
        required.ShouldContain(expected, StringComparison.Ordinal);
    }
}
