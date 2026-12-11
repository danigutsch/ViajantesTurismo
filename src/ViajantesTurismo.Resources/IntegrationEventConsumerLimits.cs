namespace ViajantesTurismo.Resources;

/// <summary>
/// Contains the delivery limits shared by the integration-event transport consumers.
/// </summary>
public static class IntegrationEventConsumerLimits
{
    /// <summary>
    /// How many failed attempts a transport consumer makes before it poisons a message. A deferral does not use an attempt.
    /// </summary>
    /// <remarks>
    /// ponytail: a fixed attempt budget; make it configurable when operations sets a per-environment retry SLO.
    /// </remarks>
    public const int MaxConsumeAttempts = 10;
}
