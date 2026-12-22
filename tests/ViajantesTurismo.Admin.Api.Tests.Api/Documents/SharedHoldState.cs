using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>The holds and pending releases of one document that several hosts work on, each signed in as a different member.</summary>
internal sealed class SharedHoldState
{
    /// <summary>Gets the held document.</summary>
    public Guid DocumentId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the lineage the document resolves to.</summary>
    public Guid LineageId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the holds every host works on.</summary>
    public InMemoryDispositionHoldStore Holds { get; } = new();

    /// <summary>Gets the pending releases every host works on.</summary>
    public InMemoryDocumentHoldReleaseStore Releases { get; } = new();
}
