using ViajantesTurismo.Admin.Contracts.IntegrationEvents;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

public sealed class IntegrationEventPayloadLimitTests
{
    [Fact]
    public void An_integration_event_within_the_payload_limit_is_serialized()
    {
        // Arrange
        var serializer = GeneratedIntegrationEventSerializerTestServices.CreateLimitedSerializer();
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "RIO-2026",
            new string('a', 100));

        // Act
        var json = serializer.Serialize(integrationEvent);

        // Assert
        json.ShouldContain("RIO-2026", StringComparison.Ordinal);
    }

    [Fact]
    public void An_integration_event_over_the_payload_limit_fails_where_it_is_created_without_naming_the_payload()
    {
        // Arrange
        var serializer = GeneratedIntegrationEventSerializerTestServices.CreateLimitedSerializer();
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "RIO-2026",
            new string('a', IntegrationEventLimits.MaxPayloadBytes));
        Func<string> serialize = () => serializer.Serialize(integrationEvent);

        // Act
        var exception = serialize.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain(AdminTourCreatedIntegrationEvent.EventType, StringComparison.Ordinal);
        exception.Message.ShouldNotContain("aaaa", StringComparison.Ordinal);
    }
}
