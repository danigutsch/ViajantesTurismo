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

    [Fact]
    public void Accented_text_within_the_limit_once_serialized_is_accepted()
    {
        // Arrange
        var serializer = GeneratedIntegrationEventSerializerTestServices.CreateLimitedSerializer();
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "RIO-2026",
            string.Concat(Enumerable.Repeat("Atlântico ", 3_500)));

        // Act
        var size = System.Text.Encoding.UTF8.GetByteCount(serializer.Serialize(integrationEvent));

        // Assert
        size.ShouldBeGreaterThan(40_000);
        size.ShouldBeLessThanOrEqualTo(IntegrationEventLimits.MaxPayloadBytes);
    }

    [Fact]
    public void Accented_text_counts_by_its_serialized_size_not_its_character_count()
    {
        // Arrange
        var serializer = GeneratedIntegrationEventSerializerTestServices.CreateLimitedSerializer();
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "RIO-2026",
            string.Concat(Enumerable.Repeat("Atlântico ", 5_500)));
        Func<string> serialize = () => serializer.Serialize(integrationEvent);

        // Act
        var exception = serialize.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain(AdminTourCreatedIntegrationEvent.EventType, StringComparison.Ordinal);
    }
}
