namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

/// <summary>Verifies that the deployment bootstrap refuses to run without the caller's data transaction.</summary>
public sealed class BrandingDeploymentBootstrapGuardTests
{
    [Fact]
    public async Task Deployment_bootstrap_requires_the_data_transaction()
    {
        // Arrange
        Func<Task> bootstrap = async () => _ = await BrandingInfrastructureDependencyInjection.BootstrapBrandingRevisions(
            transaction: null!, commandTimeoutSeconds: 30, TestContext.Current.CancellationToken);

        // Act
        var exception = await bootstrap.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("transaction");
    }
}
