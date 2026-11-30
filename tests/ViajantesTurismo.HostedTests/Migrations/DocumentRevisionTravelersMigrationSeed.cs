using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.Npgsql.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.HostedTests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>
/// The bookings and document revisions the traveler backfill rehearsal stores before it returns to the predecessor
/// schema: a booking with a companion, a booking without one, a booking whose companion left before the migration,
/// and a tour document.
/// </summary>
/// <param name="CoupleRevisionIds">The two revisions of the booking that still has its companion.</param>
/// <param name="CoupleTravelers">The principal traveler and the companion of that booking.</param>
/// <param name="SoloRevisionId">The revision of the booking without a companion.</param>
/// <param name="SoloTraveler">The principal traveler of that booking.</param>
/// <param name="FormerRevisionId">The revision generated while the third booking still had a companion.</param>
/// <param name="FormerPrincipal">The principal traveler of the third booking.</param>
/// <param name="FormerCompanion">The companion who left the third booking before the migration.</param>
/// <param name="TourRevisionId">The revision of the tour document.</param>
internal sealed record DocumentRevisionTravelersMigrationSeed(
    Guid[] CoupleRevisionIds,
    Guid[] CoupleTravelers,
    Guid SoloRevisionId,
    Guid SoloTraveler,
    Guid FormerRevisionId,
    Guid FormerPrincipal,
    Guid FormerCompanion,
    Guid TourRevisionId)
{
    /// <summary>Stores the rehearsal data through the current Admin model.</summary>
    /// <param name="context">A design-time Admin context at the current schema.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The identifiers the assertions read back.</returns>
    public static async Task<DocumentRevisionTravelersMigrationSeed> Store(DbContext context, CancellationToken ct)
    {
        var admin = (AdminWriteDbContext)context;
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var customers = Enumerable.Range(1, 5)
            .Select(index => EntityBuilders.BuildCustomer(new CustomerOptions(Email: $"traveler-backfill-{index}@example.test")))
            .ToArray();
        var tour = EntityBuilders.BuildTour();
        var couple = Confirm(tour, TourBookingRequest.CreateDouble(
            customers[0].Id, BikeType.Regular, customers[1].Id, BikeType.Regular, RoomType.DoubleOccupancy), now);
        var solo = Confirm(tour, TourBookingRequest.CreateSingle(
            customers[2].Id, BikeType.Regular, RoomType.DoubleOccupancy, BookingDiscountDefinition.None), now);
        var former = Confirm(tour, TourBookingRequest.CreateDouble(
            customers[3].Id, BikeType.Regular, customers[4].Id, BikeType.Regular, RoomType.DoubleOccupancy), now);
        var coupleLineage = DocumentDraftInfrastructureTestData.CreateLineage(now, couple, [customers[0].Id, customers[1].Id]);
        var first = coupleLineage.Revisions.Single();
        coupleLineage.CreateRevision(
            first.Id,
            DocumentDraftInfrastructureTestData.CreateContent("2", [customers[0].Id, customers[1].Id]),
            now,
            DocumentDraftInfrastructureTestData.CreateAuditContext()).IsSuccess.ShouldBeTrue();
        coupleLineage.ClearDomainEvents();
        var soloLineage = DocumentDraftInfrastructureTestData.CreateLineage(now, solo, [customers[2].Id]);
        var formerLineage = DocumentDraftInfrastructureTestData.CreateLineage(now, former, [customers[3].Id, customers[4].Id]);
        var tourLineage = DocumentDraftInfrastructureTestData.CreateTourLineage(now, tour.Id);
        tour.UpdateBookingDetails(former, RoomType.DoubleOccupancy, BikeType.Regular, null, null).IsSuccess.ShouldBeTrue();
        admin.Customers.AddRange(customers);
        admin.Tours.Add(tour);
        admin.DocumentLineages.AddRange(coupleLineage, soloLineage, formerLineage, tourLineage);
        _ = await admin.SaveChangesAsync(ct);
        return new(
            [.. coupleLineage.Revisions.Select(revision => revision.Id)],
            [customers[0].Id, customers[1].Id],
            soloLineage.Revisions.Single().Id,
            customers[2].Id,
            formerLineage.Revisions.Single().Id,
            customers[3].Id,
            customers[4].Id,
            tourLineage.Revisions.Single().Id);
    }

    /// <summary>Reads the travelers each stored revision records, straight from the column.</summary>
    /// <param name="database">The rehearsal database.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The recorded travelers by revision.</returns>
    public static async Task<Dictionary<Guid, Guid[]>> ReadTravelers(PostgreSqlTestDatabaseLease database, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(database);
        await using var read = database.DataSource.CreateCommand("""
            SELECT "Id", "TravelerCustomerIds" FROM public."DocumentDrafts";
            """);
        await using var reader = await read.ExecuteReaderAsync(ct);
        var travelers = new Dictionary<Guid, Guid[]>();
        while (await reader.ReadAsync(ct))
        {
            travelers.Add(reader.GetGuid(0), reader.GetFieldValue<Guid[]>(1));
        }

        return travelers;
    }

    /// <summary>Checks the backfill: current travelers for booking revisions, none for the tour document or a former companion.</summary>
    /// <param name="travelers">The travelers read back by revision.</param>
    public void ShouldMatch(IReadOnlyDictionary<Guid, Guid[]> travelers)
    {
        ArgumentNullException.ThrowIfNull(travelers);
        travelers.Count.ShouldBe(5);
        travelers[CoupleRevisionIds[0]].ShouldBe(CoupleTravelers);
        travelers[CoupleRevisionIds[1]].ShouldBe(CoupleTravelers);
        travelers[SoloRevisionId].ShouldBe([SoloTraveler]);
        travelers[FormerRevisionId].ShouldBe([FormerPrincipal]);
        travelers[FormerRevisionId].ShouldNotContain(FormerCompanion);
        travelers[TourRevisionId].ShouldBeEmpty();
    }

    private static Guid Confirm(Tour tour, TourBookingRequest request, DateTime now)
    {
        var booking = tour.AddBooking(request, now).Value;
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        return booking.Id;
    }
}
