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
        hostedServices.ShouldContain("BrandingLogoReclamationHostedService");
    }

    [Fact]
    public void The_serializer_refuses_an_event_without_a_branding_contract()
    {
        // Arrange
        var serializer = new BrandingIntegrationEventSerializer();
        var integrationEvent = new UnregisteredBrandingTestIntegrationEvent(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch);

        // Act
        var serialize = () => serializer.Serialize(integrationEvent);

        // Assert
        serialize.ShouldThrow<NotSupportedException>()
            .Message.ShouldContain(nameof(UnregisteredBrandingTestIntegrationEvent), StringComparison.Ordinal);
    }

    [Fact]
    public void The_logo_routes_name_the_logo_segment_and_its_content_address_parameter()
    {
        // Act
        var publicTemplate = BrandingLogoPath.Template;
        var managementTemplate = BrandingLogoPath.ManagementTemplate;

        // Assert
        publicTemplate.ShouldBe("/logo/{sha256}");
        managementTemplate.ShouldBe("/logo");
    }

    [Fact]
    public void A_missing_value_is_not_a_content_address()
    {
        // Act
        var valid = BrandingLogoPath.IsContentAddress(null);

        // Assert
        valid.ShouldBeFalse();
    }
}
