using Microsoft.Extensions.Options;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.UnitTests.Infrastructure;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class SchemaChangeOptionsTests
{
    [Theory]
    [InlineData("Development", "RuntimeMigrations")]
    [InlineData("Staging", "GovernedExecutor")]
    [InlineData("Production", "GovernedExecutor")]
    public void The_unset_owner_is_the_initializer_only_in_development(string environmentName, string expected)
    {
        // Arrange
        string? configuredOwner = null;

        // Act
        var owner = SchemaChangeOwnership.Resolve(environmentName, configuredOwner);

        // Assert
        owner.ToString().ShouldBe(expected);
    }

    [Theory]
    [InlineData("Development", "GovernedExecutor", "GovernedExecutor")]
    [InlineData("Production", "RuntimeMigrations", "RuntimeMigrations")]
    [InlineData("Production", "runtimemigrations", "RuntimeMigrations")]
    public void A_configured_owner_replaces_the_environment_default(
        string environmentName, string configuredOwner, string expected)
    {
        // Arrange
        var environment = environmentName;

        // Act
        var owner = SchemaChangeOwnership.Resolve(environment, configuredOwner);

        // Assert
        owner.ToString().ShouldBe(expected);
    }

    [Fact]
    public void An_owner_outside_the_defined_choices_fails_validation()
    {
        // Arrange
        const string undefinedOwner = "7";

        // Act
        Action resolve = () => _ = SchemaChangeOwnership.Resolve("Production", undefinedOwner);

        // Assert
        var failure = resolve.ShouldThrow<OptionsValidationException>();
        failure.Message.ShouldContain("SchemaChanges:Owner must be GovernedExecutor or RuntimeMigrations.", StringComparison.Ordinal);
    }

    [Fact]
    public void An_unreadable_owner_is_rejected_instead_of_falling_back_to_a_default()
    {
        // Arrange
        const string unreadableOwner = "EfMigrations";

        // Act
        Action resolve = () => _ = SchemaChangeOwnership.Resolve("Development", unreadableOwner);

        // Assert
        resolve.ShouldThrow<InvalidOperationException>();
    }
}
