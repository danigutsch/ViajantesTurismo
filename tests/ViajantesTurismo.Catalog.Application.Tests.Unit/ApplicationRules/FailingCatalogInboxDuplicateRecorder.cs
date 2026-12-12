using SharedKernel.Idempotency;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Fails every duplicate observation and counts the attempts.</summary>
internal sealed class FailingCatalogInboxDuplicateRecorder : ICatalogInboxDuplicateRecorder
{
    /// <summary>Gets how many duplicate observations were attempted.</summary>
    public int Attempts
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public Task Record(IdempotencyScope scope, Guid eventId, DateTimeOffset observedAt, CancellationToken ct)
    {
        Attempts++;
        throw new InvalidOperationException("Simulated duplicate observation failure.");
    }
}
