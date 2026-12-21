using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>A stored document whose revision under test is in a named lifecycle state, with the handlers over its store.</summary>
internal sealed class DocumentRevisionScenario
{
    private DocumentRevisionScenario(TravelDocument document, DocumentRevision revision)
    {
        Document = document;
        Revision = revision;
        Store.Add(document);
    }

    /// <summary>Gets the stored document.</summary>
    public TravelDocument Document
    {
        get;
    }

    /// <summary>Gets the revision under test.</summary>
    public DocumentRevision Revision
    {
        get;
    }

    /// <summary>Gets the document store.</summary>
    public FakeDocumentStore Store
    {
        get;
    } = new();

    /// <summary>Gets the current source versions, which match the drafted ones until a test changes them.</summary>
    public FakeDocumentSourceVersionReader Sources
    {
        get;
    } = new();

    /// <summary>Gets the disposition history.</summary>
    public FakeDocumentDispositionHistoryStore History
    {
        get;
    } = new();

    /// <summary>Gets the finalize handler.</summary>
    public FinalizeDocumentCommandHandler FinalizeHandler => new(History, Store, TimeProvider.System, Sources);

    /// <summary>Gets the review start handler.</summary>
    public BeginDocumentReviewCommandHandler BeginReviewHandler => new(Store, TimeProvider.System);

    /// <summary>Gets the approval handler.</summary>
    public ApproveDocumentCommandHandler ApproveHandler => new(Store, TimeProvider.System, Sources);

    /// <summary>Gets the change request handler.</summary>
    public RequestDocumentChangesCommandHandler RequestChangesHandler => new(Store, TimeProvider.System);

    /// <summary>Gets the void handler.</summary>
    public VoidDocumentCommandHandler VoidHandler => new(History, Store, TimeProvider.System);

    /// <summary>Gets the field update handler.</summary>
    public UpdateDocumentFieldCommandHandler UpdateFieldHandler => new(Store, TimeProvider.System);

    /// <summary>Gets the finalized artifact download handler.</summary>
    public GetFinalizedDocumentArtifactHandler DownloadHandler => new(Store);

    /// <summary>Stores a generated draft.</summary>
    public static DocumentRevisionScenario Draft(string templateVersion = "1")
    {
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), templateVersion: templateVersion);
        return new DocumentRevisionScenario(document, document.Latest());
    }

    /// <summary>Stores a draft whose review started.</summary>
    public static DocumentRevisionScenario InReview(string templateVersion = "1")
    {
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now, templateVersion: templateVersion);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        return new DocumentRevisionScenario(document, revision);
    }

    /// <summary>Stores a reviewed and approved revision.</summary>
    public static DocumentRevisionScenario Approved(string templateVersion = "1")
    {
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now, templateVersion: templateVersion);
        var revision = document.Latest();
        _ = document.Approved(revision.Id, now);
        return new DocumentRevisionScenario(document, revision);
    }

    /// <summary>Stores a finalized revision.</summary>
    public static DocumentRevisionScenario Finalized()
    {
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.Approved(revision.Id, now).Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        return new DocumentRevisionScenario(document, revision);
    }

    /// <summary>Stores a finalized revision that was then voided.</summary>
    public static DocumentRevisionScenario Voided()
    {
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.Approved(revision.Id, now).Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        return new DocumentRevisionScenario(document, revision);
    }

    /// <summary>Stores a document with a history the test built, targeting the given revision.</summary>
    public static DocumentRevisionScenario Holding(TravelDocument document, DocumentRevision revision) => new(document, revision);
}
