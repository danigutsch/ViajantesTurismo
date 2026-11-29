using Microsoft.EntityFrameworkCore;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.UnitTests.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Documents;

/// <summary>
/// Wires the restore replay target to an in-memory Admin write context and an in-memory hold store.
/// </summary>
internal sealed class DocumentRestoreReplayTargetScenario : IAsyncDisposable
{
    private readonly AdminWriteDbContextTestScope scope;
    private readonly InMemoryDispositionHoldStore holds = new();

    private DocumentRestoreReplayTargetScenario()
    {
        scope = DocumentAuditTrailSinkTestData.CreateContext();
        Target = new DocumentRestoreReplayTarget(scope.DbContext, holds);
    }

    /// <summary>Gets the fixed UTC time the scenario's holds and revisions use.</summary>
    public static DateTimeOffset Now { get; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the target under test.</summary>
    public DocumentRestoreReplayTarget Target
    {
        get;
    }

    /// <summary>Gets whether the write context tracks any hold.</summary>
    public bool TracksAnyHold => scope.DbContext.ChangeTracker.Entries<Hold>().Any();

    /// <summary>Creates a scenario with an empty restored database and hold store.</summary>
    public static DocumentRestoreReplayTargetScenario Create() => new();

    /// <summary>Stores an active hold on <paramref name="lineageId" /> and returns it.</summary>
    public Hold AddHold(Guid lineageId)
    {
        var hold = Hold.Place(
            DocumentHoldScopes.ForLineage(lineageId),
            HoldBasis.LegalClaim,
            "purpose.claim-001",
            "authority:case-0001",
            "actor-0001",
            Now,
            Now,
            Now.AddDays(90));
        holds.Holds.Add(hold);
        return hold;
    }

    /// <summary>Saves a lineage whose only revision is finalized and returns that revision's identifier.</summary>
    public async Task<Guid> AddFinalizedRevision(CancellationToken ct)
    {
        var now = Now.UtcDateTime;
        var auditContext = DocumentAuditTestData.CreateContext();
        var lineage = DocumentLineageTestData.Create(now: now);
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        lineage.BeginReview(revision.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(revision.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Finalize(revision.Id, "artifact"u8.ToArray(), now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        var dbContext = scope.DbContext;
        dbContext.DocumentLineages.Add(lineage);
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();
        return revision.Id;
    }

    /// <summary>Returns whether the restored database still holds the revision.</summary>
    public Task<bool> HasRevision(Guid revisionId, CancellationToken ct) =>
        scope.DbContext.DocumentDrafts.AsNoTracking().AnyAsync(document => document.Id == revisionId, ct);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => scope.DisposeAsync();
}
