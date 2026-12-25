using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class CiSliceConfigurationTests
{
    [Fact]
    public void Chromium_uses_preinstalled_dependencies_only_on_the_verified_hosted_runner()
    {
        // Arrange
        var file = RepositoryFile.Workflow("ci.yml");

        // Act
        var workflow = file.Read();

        // Assert
        workflow.ShouldContain("      playwright-dependencies: ${{ vars.CI_UBUNTU_RUNNER != 'ubuntu-26.04' }}\n", StringComparison.Ordinal);
    }
}
