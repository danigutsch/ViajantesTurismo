using SharedKernel.Messaging.IntegrationEvents;

namespace ViajantesTurismo.Admin.Contracts.IntegrationEvents;

/// <summary>Defines the payload limit that every integration event of the platform keeps, so an oversized event fails where it is created and never reaches the outbox.</summary>
public static class IntegrationEventLimits
{
    /// <summary>The maximum UTF-8 size of a serialized integration event payload, 64 KiB.</summary>
    public const int MaxPayloadBytes = 64 * 1024;

    /// <summary>Creates the payload limits that apply to every integration event.</summary>
    /// <returns>The limits.</returns>
    public static IntegrationEventPayloadLimits Payloads() => new(MaxPayloadBytes);
}
