namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
public sealed class BrandingInfrastructureContractTests
{
    [Fact]
    public void The_default_registration_runs_the_outbox_relay_and_logo_reclamation()
    {
        // Arrange
        using var scope = BrandingInfrastructureRegistrationScope.CreateWithDefaultRegistration();

        // Act
        var relayCount = scope.GetMessagingRegistrations().OutboxRelayCount;
        var hostedServices = scope.HostedServiceNames();

        // Assert
        relayCount.ShouldBe(1);
        hostedServices.ShouldContain(name => name.StartsWith("BrandingLogoReclamationHostedService", StringComparison.Ordinal));
    }
}
