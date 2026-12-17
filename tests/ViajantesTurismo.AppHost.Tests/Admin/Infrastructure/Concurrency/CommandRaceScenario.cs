using Microsoft.Extensions.DependencyInjection;
using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

/// <summary>Runs two commands through the real mediator, transaction and stores on PostgreSQL, both past their reads before either writes.</summary>
internal sealed class CommandRaceScenario : IAsyncDisposable
{
    private CommandRaceScenario(
        PostgreSqlDocumentStoreScenario database, Guid bookingId, Guid customerId, Action<IServiceCollection>? configure)
    {
        Database = database;
        BookingId = bookingId;
        CustomerId = customerId;
        Session = SubjectRequestPostgreSqlSession.Create(database.ConnectionString, configure);
    }

    /// <summary>The migrated database.</summary>
    public PostgreSqlDocumentStoreScenario Database
    {
        get;
    }

    /// <summary>Sends single commands and reads the stored result.</summary>
    public SubjectRequestPostgreSqlSession Session
    {
        get;
    }

    /// <summary>A stored confirmed booking.</summary>
    public Guid BookingId
    {
        get;
    }

    /// <summary>The principal traveler of the booking.</summary>
    public Guid CustomerId
    {
        get;
    }

    /// <summary>Creates a migrated database with one confirmed booking.</summary>
    /// <param name="fixture">The database server.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <param name="configure">Adds or replaces services for one test, or <see langword="null" />.</param>
    public static async Task<CommandRaceScenario> Create(
        AppHostPostgreSqlFixture fixture, CancellationToken ct, Action<IServiceCollection>? configure = null)
    {
        var database = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var (bookingId, customerId, _) = await database.SeedConfirmedDoubleBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        return new CommandRaceScenario(database, bookingId, customerId, configure);
    }

    /// <summary>Starts both commands, lets neither write to the tables before both have read, and returns their errors in order.</summary>
    /// <param name="heldTables">The names of the tables the commands write first.</param>
    /// <param name="first">The first command.</param>
    /// <param name="second">The second command.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The error of each command, or <see langword="null" /> for a command that succeeded.</returns>
    public async Task<ResultError?[]> Race<TFirst, TSecond>(IReadOnlyCollection<string> heldTables, ICommand<TFirst> first, ICommand<TSecond> second, CancellationToken ct)
        where TFirst : struct, IResultLike<TFirst>
        where TSecond : struct, IResultLike<TSecond>
    {
        await using var writes = await TableInsertLock.Take(Database.DataSource, heldTables, ct);
        var firstRun = Send(first, ct);
        await writes.WaitForWaiters(1, ct);
        var secondRun = Send(second, ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        return await Task.WhenAll(firstRun, secondRun);
    }

    /// <summary>Sends one command that prepares the race and must succeed.</summary>
    public async Task Prepare<TResponse>(ICommand<TResponse> command, CancellationToken ct)
        where TResponse : struct, IResultLike<TResponse>
    {
        var error = await Send(command, ct);
        error.ShouldBeNull();
    }

    /// <summary>Sends one command and returns its error, or <see langword="null" /> when it succeeded.</summary>
    public async Task<ResultError?> Send<TResponse>(ICommand<TResponse> command, CancellationToken ct)
        where TResponse : struct, IResultLike<TResponse> => (await Session.Send(command, ct)).ErrorDetails;

    /// <summary>The audit context of a request that one actor sends.</summary>
    public static DocumentAuditContext Actor(string subjectId) => DocumentAuditContext.Create(subjectId, Guid.CreateVersion7().ToString("N")).Value;

    /// <summary>Stores a document and places a hold on it.</summary>
    public async Task<(Guid DocumentId, Guid HoldId)> PlaceHold(CancellationToken ct)
    {
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentInfrastructureTestData.CreateDocument(now);
        await Database.Seed(lineage);
        var documentId = lineage.Latest().Id;
        var placed = await Session.Send(
            new PlaceDocumentHoldCommand(documentId, Guid.CreateVersion7(), HoldBasis.LegalClaim, "purpose.claim", "authority:case", now.AddDays(90), null, Actor("ana")), ct);
        placed.IsSuccess.ShouldBeTrue();
        return (documentId, placed.Value.Id);
    }

    /// <summary>Reads whether a hold is released, how many release requests it has and which hold operations succeeded, in order.</summary>
    public async Task<(bool Released, int Requests, DocumentAuditOperation[] Operations)> ReadHoldRelease(Guid documentId, Guid holdId, CancellationToken ct)
    {
        var (released, requests) = await Session.ReadHoldRelease(holdId, ct);
        var audits = await Database.GetDocumentAuditsForDocument(documentId, ct);
        return (released, requests, [.. audits.Select(audit => audit.Operation)]);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Session.DisposeAsync();
        await Database.DisposeAsync();
    }
}
