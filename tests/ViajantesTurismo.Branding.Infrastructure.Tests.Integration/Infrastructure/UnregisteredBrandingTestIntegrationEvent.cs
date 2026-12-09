using SharedKernel.Messaging.IntegrationEvents;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration.Infrastructure;

/// <summary>An integration event the Branding serializer has no contract for.</summary>
/// <param name="EventId">The event identifier.</param>
/// <param name="OccurredAt">The instant the event occurred.</param>
internal sealed record UnregisteredBrandingTestIntegrationEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    /// <inheritdoc />
    public static string EventType => "branding.test.unregistered";

    /// <inheritdoc />
    public static int EventVersion => 1;
}
