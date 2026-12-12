using SharedKernel.Messaging;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure.Messaging;

/// <summary>Rejects every publication with an exception whose message contains synthetic personal data.</summary>
/// <param name="message">The exception message that must never reach the database.</param>
internal sealed class FailingEventEnvelopePublisher(string message) : IEventEnvelopePublisher
{
    /// <inheritdoc />
    public ValueTask Publish(EventEnvelope envelope, CancellationToken ct) => throw new InvalidOperationException(message);
}
