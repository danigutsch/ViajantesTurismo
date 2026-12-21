using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>A new database holding one confirmed double booking, with a data-subject request session over it.</summary>
internal sealed class SubjectBookingScenario : IAsyncDisposable
{
    private readonly PostgreSqlDocumentStoreScenario store;
    private readonly DateTimeOffset createdAt;
    private readonly Guid bookingId;
    private readonly Guid principalId;
    private readonly Guid companionId;
    private readonly SubjectRequestPostgreSqlSession session;

    private SubjectBookingScenario(PostgreSqlDocumentStoreScenario store, DateTimeOffset createdAt, (Guid Booking, Guid Principal, Guid Companion) ids)
    {
        this.store = store;
        this.createdAt = createdAt;
        (bookingId, principalId, companionId) = ids;
        session = SubjectRequestPostgreSqlSession.Create(store.ConnectionString);
    }

    /// <summary>Starts from a confirmed booking of a principal traveler and a companion, with no documents.</summary>
    public static async ValueTask<SubjectBookingScenario> ConfirmedDoubleBooking(AppHostPostgreSqlFixture fixture, CancellationToken ct)
    {
        var store = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        try
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var ids = await store.SeedConfirmedDoubleBooking(now, ct);
            return new SubjectBookingScenario(store, now, ids);
        }
        catch
        {
            await store.DisposeAsync();
            throw;
        }
    }

    /// <summary>Gets the seeded booking, its travelers and the request session.</summary>
    public void Deconstruct(out Guid booking, out Guid principal, out Guid companion, out SubjectRequestPostgreSqlSession requests) =>
        (booking, principal, companion, requests) = (bookingId, principalId, companionId, session);

    /// <summary>Stores a booking document with a finalized first revision and a draft second one.</summary>
    /// <param name="travelerCustomerIds">The travelers both revisions were generated for, or null for one synthetic traveler.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task<SeededSubjectDocument> SeedFinalizedDocumentWithDraft(IReadOnlyList<Guid>? travelerCustomerIds, CancellationToken ct)
    {
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(createdAt, bookingId, travelerCustomerIds);
        await session.Seed(document, ct);
        return new SeededSubjectDocument(
            document.Id,
            document.Lineage.Revisions.Where(revision => revision.IsFinalized).ShouldHaveSingleItem().Id,
            document.Lineage.Revisions.Where(revision => !revision.IsFinalized).ShouldHaveSingleItem().Id);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await session.DisposeAsync();
        await store.DisposeAsync();
    }
}
