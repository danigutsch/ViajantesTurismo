using SharedKernel.EventSourcing;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

public sealed class CancelledProjection : IProjection
{
    public string Name => "catalog.cancelled";

    public ValueTask Apply(EventEnvelope envelope, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }
}
