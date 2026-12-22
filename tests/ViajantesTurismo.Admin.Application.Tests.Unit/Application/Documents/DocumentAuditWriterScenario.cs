using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>The document audit writer over an empty audit store and a unit of work that has saved nothing.</summary>
internal sealed class DocumentAuditWriterScenario
{
    private DocumentAuditWriterScenario(TimeProvider clock)
    {
        Writer = new DocumentAuditWriter(AuditStore, UnitOfWork, clock);
    }

    /// <summary>Gets the store that receives the audit records.</summary>
    public FakeDocumentAuditStore AuditStore { get; } = new();

    /// <summary>Gets the unit of work the writer saves through.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the writer under test.</summary>
    public DocumentAuditWriter Writer
    {
        get;
    }

    /// <summary>Creates a writer that reads the system clock.</summary>
    public static DocumentAuditWriterScenario Create() => new(TimeProvider.System);

    /// <summary>Creates a writer whose clock reports the instant.</summary>
    public static DocumentAuditWriterScenario At(DateTimeOffset occurredAt) => new(new FakeTimeProvider(occurredAt));
}
