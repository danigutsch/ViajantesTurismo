using Npgsql;
using SharedKernel.Mediator;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Application.Bookings.CreateBooking;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDiscount;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingNotes;
using ViajantesTurismo.Admin.Application.Customers.CreateCustomer;
using ViajantesTurismo.Admin.Application.Customers.UpdateCustomer;
using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

/// <summary>Runs two commands on one tour or one customer through the real mediator, transaction and stores on PostgreSQL, both past their reads before either writes.</summary>
internal sealed class ConcurrentCommandScenario : IAsyncDisposable
{
    private readonly PostgreSqlDocumentStoreScenario database;
    private readonly SubjectRequestPostgreSqlSession session;

    private ConcurrentCommandScenario(PostgreSqlDocumentStoreScenario database)
    {
        this.database = database;
        session = SubjectRequestPostgreSqlSession.Create(database.ConnectionString);
    }

    /// <summary>The stored tour, which has one place.</summary>
    public Guid TourId { get; } = Guid.CreateVersion7();

    /// <summary>The stored customer.</summary>
    public Guid CustomerId { get; } = Guid.CreateVersion7();

    /// <summary>The first pending booking of the tour.</summary>
    public Guid FirstBookingId { get; } = Guid.CreateVersion7();

    /// <summary>The second pending booking of the tour.</summary>
    public Guid SecondBookingId { get; } = Guid.CreateVersion7();

    /// <summary>Creates a database with one customer and one tour that has one place and two pending bookings.</summary>
    public static async Task<ConcurrentCommandScenario> Create(AppHostPostgreSqlFixture fixture, CancellationToken ct)
    {
        var database = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        _ = await database.SeedConfirmedDoubleBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        var scenario = new ConcurrentCommandScenario(database);
        var customer = DtoBuilders.BuildCreateCustomerDto(email: "concurrent@example.com");
        (await scenario.session.Send(new CreateCustomerCommand(
            scenario.CustomerId, customer.PersonalInfo, customer.IdentificationInfo, customer.ContactInfo, customer.Address, customer.PhysicalInfo,
            customer.AccommodationPreferences, customer.EmergencyContact, customer.MedicalInfo), ct)).IsSuccess.ShouldBeTrue();
        (await scenario.session.Send(new CreateTourCommand(
            scenario.TourId, "concurrent-tour", "Concurrent tour", new DateOnly(2030, 3, 10), new DateOnly(2030, 3, 20),
            1_500m, 250m, 100m, 180m, "EUR", ["Guide"], 1, 1), ct)).IsSuccess.ShouldBeTrue();
        (await scenario.AddBooking(scenario.FirstBookingId)(ct)).ShouldBeNull();
        (await scenario.AddBooking(scenario.SecondBookingId)(ct)).ShouldBeNull();
        return scenario;
    }

    /// <summary>An edit of the tour details that changes its name.</summary>
    public Func<CancellationToken, Task<ResultError?>> RenameTour(string name) => Send(new UpdateTourCommand(
        TourId, static _ => true, "concurrent-tour", name, new DateOnly(2030, 3, 10), new DateOnly(2030, 3, 20), 1_500m, 250m, 100m, 180m, "EUR", ["Guide"], 1, 1));

    /// <summary>An edit of the customer details that changes the first name.</summary>
    public Func<CancellationToken, Task<ResultError?>> RenameCustomer(string firstName)
    {
        var customer = DtoBuilders.BuildCreateCustomerDto(firstName: firstName, email: "concurrent@example.com");
        return Send(new UpdateCustomerCommand(
            CustomerId, static _ => true, customer.PersonalInfo, customer.IdentificationInfo, customer.ContactInfo, customer.Address, customer.PhysicalInfo,
            customer.AccommodationPreferences, customer.EmergencyContact, customer.MedicalInfo));
    }

    /// <summary>A new pending booking of the stored customer.</summary>
    public Func<CancellationToken, Task<ResultError?>> AddBooking(Guid bookingId) => async ct => (await session.Send(new CreateBookingCommand(
        bookingId, TourId, CustomerId, BikeTypeDto.Regular, null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null), ct)).ErrorDetails;

    /// <summary>The confirmation of a booking.</summary>
    public Func<CancellationToken, Task<ResultError?>> ConfirmBooking(Guid bookingId) => Send(new ConfirmBookingCommand(bookingId));

    /// <summary>New notes on a booking.</summary>
    public Func<CancellationToken, Task<ResultError?>> ChangeNotes(Guid bookingId) => Send(new UpdateBookingNotesCommand(bookingId, "Concurrent notes"));

    /// <summary>A new discount on a booking.</summary>
    public Func<CancellationToken, Task<ResultError?>> ChangeDiscount(Guid bookingId) =>
        Send(new UpdateBookingDiscountCommand(bookingId, DiscountTypeDto.Percentage, 10m, "Concurrent discount"));

    /// <summary>Starts both commands, lets neither write before both have read, and returns their errors in order.</summary>
    public async Task<ResultError?[]> Race(
        Func<CancellationToken, Task<ResultError?>> first, Func<CancellationToken, Task<ResultError?>> second, CancellationToken ct)
    {
        await using var writes = await TableInsertLock.Take(database.DataSource, ["Tours", "Booking", "Customers", "CustomerPersonalInfo"], ct);
        var firstRun = first(ct);
        var secondRun = second(ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        return await Task.WhenAll(firstRun, secondRun);
    }

    /// <summary>Reads the name of the tour, the first name of the customer and the number of confirmed bookings on the tour.</summary>
    public async Task<(string TourName, string FirstName, long Confirmed)> Read(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT tour."Name", person."FirstName",
                (SELECT count(*) FROM "Booking" WHERE "TourId" = tour."Id" AND "Status" = 'Confirmed')
            FROM "Tours" AS tour, "CustomerPersonalInfo" AS person
            WHERE tour."Id" = @tour AND person."CustomerId" = @customer
            """);
        _ = command.Parameters.AddWithValue("tour", TourId);
        _ = command.Parameters.AddWithValue("customer", CustomerId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        (await reader.ReadAsync(ct)).ShouldBeTrue();
        return (reader.GetString(0), reader.GetString(1), reader.GetInt64(2));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await session.DisposeAsync();
        await database.DisposeAsync();
    }

    private Func<CancellationToken, Task<ResultError?>> Send(ICommand<Result> command) =>
        async ct => (await session.Send(command, ct)).ErrorDetails;
}
