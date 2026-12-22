using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Owns a source database of three documents whose audit records are past their retention, plus one fresh audit record of
/// the second document, with a hold placed on the first document at the backup point.
/// </summary>
internal sealed class ExpiredAuditsSourceScenario : IAsyncDisposable
{
    private ExpiredAuditsSourceScenario(
        PostgreSqlDocumentStoreScenario database,
        FakeTimeProvider clock,
        DocumentHoldPostgreSqlHarness harness,
        (Guid First, Guid Second, Guid Third) documents,
        (DocumentAuditRecord First, DocumentAuditRecord Second, DocumentAuditRecord Third, DocumentAuditRecord Fresh) audits,
        Guid firstHold)
    {
        Database = database;
        Clock = clock;
        Harness = harness;
        FirstDocument = documents.First;
        SecondDocument = documents.Second;
        ThirdDocument = documents.Third;
        FirstAudit = audits.First;
        SecondAudit = audits.Second;
        ThirdAudit = audits.Third;
        FreshAudit = audits.Fresh;
        FirstHold = firstHold;
    }

    /// <summary>Gets the source database.</summary>
    public PostgreSqlDocumentStoreScenario Database
    {
        get;
    }

    /// <summary>Gets the clock of the source harness, which starts at the backup point.</summary>
    public FakeTimeProvider Clock
    {
        get;
    }

    /// <summary>Gets the harness over the source database.</summary>
    public DocumentHoldPostgreSqlHarness Harness
    {
        get;
    }

    /// <summary>Gets the revision of the first document, which holds the first audit record and the hold.</summary>
    public Guid FirstDocument
    {
        get;
    }

    /// <summary>Gets the revision of the second document, which holds the second and the fresh audit record.</summary>
    public Guid SecondDocument
    {
        get;
    }

    /// <summary>Gets the revision of the third document, which holds the third audit record.</summary>
    public Guid ThirdDocument
    {
        get;
    }

    /// <summary>Gets the expired audit record of the first document.</summary>
    public DocumentAuditRecord FirstAudit
    {
        get;
    }

    /// <summary>Gets the expired audit record of the second document.</summary>
    public DocumentAuditRecord SecondAudit
    {
        get;
    }

    /// <summary>Gets the expired audit record of the third document.</summary>
    public DocumentAuditRecord ThirdAudit
    {
        get;
    }

    /// <summary>Gets the audit record of the second document that is still within its retention.</summary>
    public DocumentAuditRecord FreshAudit
    {
        get;
    }

    /// <summary>Gets the hold placed on the first document at the backup point.</summary>
    public Guid FirstHold
    {
        get;
    }

    /// <summary>Creates the source database with all of its audit records saved and the first document held at <paramref name="backupPoint" />.</summary>
    public static async Task<ExpiredAuditsSourceScenario> WithFirstDocumentHeld(
        AppHostPostgreSqlFixture fixture, DateTimeOffset backupPoint, CancellationToken ct)
    {
        var expired = backupPoint.UtcDateTime.AddMonths(-DocumentAuditLimits.RetentionMonths - 1);
        var createdAt = backupPoint.AddMonths(-DocumentAuditLimits.RetentionMonths - 1).AddDays(-1);
        var first = DocumentInfrastructureTestData.CreateDocument(createdAt);
        var second = DocumentInfrastructureTestData.CreateDocument(createdAt);
        var third = DocumentInfrastructureTestData.CreateDocument(createdAt);
        var firstDocument = first.Revisions.ShouldHaveSingleItem().Id;
        var secondDocument = second.Revisions.ShouldHaveSingleItem().Id;
        var thirdDocument = third.Revisions.ShouldHaveSingleItem().Id;
        var firstAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, firstDocument, first.BookingId);
        var secondAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, secondDocument, second.BookingId);
        var thirdAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, thirdDocument, third.BookingId);
        var freshAudit = DocumentAuditInfrastructureTestData.CreateRecord(backupPoint.UtcDateTime.AddDays(-1), secondDocument, second.BookingId);
        var database = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        DocumentHoldPostgreSqlHarness? harness = null;
        try
        {
            await database.Seed(first, second, third);
            var clock = new FakeTimeProvider(backupPoint);
            harness = DocumentHoldPostgreSqlHarness.Create(database.ConnectionString, timeProvider: clock);
            foreach (var audit in new[] { firstAudit, secondAudit, thirdAudit, freshAudit })
            {
                await harness.SaveAudit(audit, ct);
            }

            var firstHold = await harness.Place(firstDocument, ct);
            return new ExpiredAuditsSourceScenario(
                database,
                clock,
                harness,
                (firstDocument, secondDocument, thirdDocument),
                (firstAudit, secondAudit, thirdAudit, freshAudit),
                firstHold);
        }
        catch
        {
            if (harness is not null)
            {
                await harness.DisposeAsync();
            }

            await database.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Harness.DisposeAsync();
        await Database.DisposeAsync();
    }
}
