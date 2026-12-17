using System.Globalization;
using SharedKernel.DocumentWorkflow;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Builds travel documents for infrastructure tests.</summary>
internal static class DocumentInfrastructureTestData
{
    /// <summary>Gets the synthetic principal traveler that the default draft records.</summary>
    public static Guid TravelerCustomerId { get; } = new("0193a3c1-6b1e-7c3a-9f0e-5d2b7a4c8e12");

    /// <summary>Creates a generated service contract for one source, for the given travelers or one synthetic traveler.</summary>
    public static TravelDocumentDraft CreateDraft(
        Guid sourceId,
        string templateVersion = "1",
        IReadOnlyList<Guid>? travelerCustomerIds = null,
        string? sourceVersion = null) =>
        TravelDocumentBuilder.Draft(sourceId, templateVersion, sourceVersion ?? Guid.CreateVersion7().ToString("N")) with
        {
            TravelerCustomerIds = travelerCustomerIds ?? [TravelerCustomerId],
        };

    /// <summary>Creates a fixed audit context for document operations.</summary>
    public static DocumentAuditContext CreateAuditContext() => DocumentAuditContext.Create(
        "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
        "9a3ca841b4354928861c660a6e4e1b99").Value;

    /// <summary>Creates a contract that holds one generated draft and no pending evidence.</summary>
    public static TravelDocument CreateDocument(
        DateTimeOffset createdAt,
        Guid? bookingId = null,
        IReadOnlyList<Guid>? travelerCustomerIds = null,
        string? sourceVersion = null) =>
        TravelDocumentBuilder.Create(
            createdAt: createdAt,
            draft: CreateDraft(bookingId ?? Guid.CreateVersion7(), travelerCustomerIds: travelerCustomerIds, sourceVersion: sourceVersion));

    /// <summary>Creates a tour presentation that holds one generated draft and no pending evidence.</summary>
    public static TravelDocument CreateTourDocument(DateTimeOffset createdAt, Guid tourId)
    {
        var document = TravelDocument.Create(
            Guid.CreateVersion7(),
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            CreateDraft(tourId, travelerCustomerIds: []),
            createdAt,
            CreateAuditContext());
        document.IsSuccess.ShouldBeTrue();
        document.Value.Lineage.ClearPendingAuditEntries();
        return document.Value;
    }

    /// <summary>Creates a contract whose single revision is approved and ready to finalize.</summary>
    public static TravelDocument CreateApprovedDocument(DateTimeOffset createdAt)
    {
        var document = CreateDocument(createdAt);
        _ = document.Approved(document.Latest().Id, createdAt);
        document.Lineage.ClearPendingAuditEntries();
        return document;
    }

    /// <summary>Creates a contract whose single revision is finalized.</summary>
    public static TravelDocument CreateFinalizedDocument(DateTimeOffset createdAt, Guid? bookingId = null)
    {
        var document = CreateDocument(createdAt, bookingId);
        return document.Finalized(document.Latest().Id, "artifact"u8.ToArray(), createdAt);
    }

    /// <summary>Creates a contract with the given number of revisions, one minute apart, each with a distinct template version.</summary>
    public static TravelDocument CreateDocumentWithRevisions(DateTimeOffset firstCreatedAt, int revisionCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(revisionCount, 1);

        var document = CreateDocument(firstCreatedAt);
        for (var number = 2; number <= revisionCount; number++)
        {
            _ = document.Regenerated(
                document.Latest().Id,
                firstCreatedAt.AddMinutes(number - 1),
                CreateDraft(document.Lineage.SourceId, number.ToString(CultureInfo.InvariantCulture)));
        }

        return document;
    }

    /// <summary>Creates the production document store over a write context, with no disposition hold in force.</summary>
    public static DocumentStore CreateStore(AdminWriteDbContext dbContext) => new(
        dbContext,
        new DocumentWorkflowReader<AdminWriteDbContext>(dbContext),
        CreateWorkflowStore(dbContext),
        new DocumentArtifactStore<AdminWriteDbContext>(dbContext),
        new DocumentArtifactReader<AdminWriteDbContext>(dbContext),
        new FakeDispositionHoldGuard());

    /// <summary>
    /// Stages a document that may be past its first draft. The workflow storage accepts a new lineage only as its first generated
    /// draft, so a document with more history is stored as that draft first and then saved as it is.
    /// </summary>
    public static async Task Store(AdminWriteDbContext dbContext, TravelDocument document, CancellationToken ct)
    {
        var first = document.Lineage.Snapshot().Revisions[0];
        var start = document.Lineage.Snapshot() with
        {
            HighestRevision = 1,
            HighestFinalizedRevision = 0,
            RegenerationRequiredRevisionId = null,
            Revisions =
            [
                first with
                {
                    Review = first.Review with
                    {
                        Evidence = [],
                    },
                    Status = DocumentLifecycleStatus.DraftGenerated,
                    UpdatedAt = first.CreatedAt,
                    RetentionExpiresAt = first.CreatedAt.AddDays(DocumentLimits.DraftRetentionDays),
                    FinalizedAt = null,
                    Artifact = null,
                    VoidReason = null,
                },
            ],
        };
        var workflow = CreateWorkflowStore(dbContext);
        var created = await workflow.Create(DocumentLineage.Restore(start).Value, ct);
        created.IsSuccess.ShouldBeTrue();
        _ = dbContext.TravelDocuments.Add(document);
        var bodies = new DocumentArtifactStore<AdminWriteDbContext>(dbContext);
        foreach (var pending in document.PendingArtifacts())
        {
            (await bodies.Write(pending.RevisionId, pending.Content, ct)).IsSuccess.ShouldBeTrue();
        }

        var saved = await workflow.Save(document.Lineage, created.Value.Version, ct);
        saved.IsSuccess.ShouldBeTrue();
        document.Attach(document.Lineage, saved.Value.Version);
        document.ArtifactsStored();
    }

    private static DocumentWorkflowStore<AdminWriteDbContext> CreateWorkflowStore(AdminWriteDbContext dbContext) =>
        new(dbContext, new NpgsqlConstraintViolationParser(), new DocumentLifecycleAuditTrailSink(dbContext));
}
