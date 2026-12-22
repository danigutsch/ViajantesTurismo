using PostgreSqlTestDatabase = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.BuildingBlocks;
using SharedKernel.MalwareScanning.ClamAv;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Results;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Arranges an isolated PostgreSQL database with ephemeral payment protection and a controllable clock for payment tests.</summary>
internal sealed class PostgreSqlPaymentScenario : IAsyncDisposable
{
    private const string Audience = "admin-api";
    private readonly PostgreSqlTestDatabase _database;
    private readonly PaymentProtection _protection = new(new EphemeralDataProtectionProvider());
    /// <summary>Controllable clock starting at 2030-01-05 12:00 UTC.</summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2030, 1, 5, 12, 0, 0, TimeSpan.Zero));
    private PostgreSqlPaymentScenario(PostgreSqlTestDatabase database) => _database = database;

    /// <summary>Creates a scenario over a database issued by <paramref name="fixture" />.</summary>
    public static async Task<PostgreSqlPaymentScenario> Create(AppHostPostgreSqlFixture fixture, CancellationToken ct) => new(await fixture.CreateDatabase(ct));
    /// <summary>Gets the connection string of the scenario database.</summary>
    public string ConnectionString => _database.ConnectionString;

    /// <summary>Gets the data source of the scenario database.</summary>
    public NpgsqlDataSource DataSource => _database.DataSource;
    /// <summary>Opens a payment test session against the scenario database.</summary>
    public PaymentTestSession Open(params IInterceptor[] interceptors) =>
        PaymentTestSession.Create(_database.ConnectionString, _protection, Clock, interceptors);

    /// <summary>Opens a session after bringing the scenario database to the current schema.</summary>
    public async Task<PaymentTestSession> OpenMigrated(CancellationToken ct)
    {
        var session = Open();
        try
        {
            await session.Migrate(ct);
            return session;
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Runs <paramref name="first"/> while <paramref name="overtaken"/>, which relies on an unchanged booking, has read its sources and is about
    /// to save. The save has sent nothing at that point, so it holds no lock that <paramref name="first"/> waits for. Returns the error of each.
    /// </summary>
    public async Task<(ResultError? First, ResultError? Overtaken)> Overtake(
        Func<Task<ResultError?>> first, Func<PaymentTestSession, Task<ResultError?>> overtaken, CancellationToken ct)
    {
        var pause = new BookingSavePauseInterceptor();
        await using var session = Open(pause);
        var waiting = overtaken(session);
        _ = await Task.WhenAny(pause.Reached, waiting).WaitAsync(ct);
        var committed = await first();
        pause.Release();
        return (committed, await waiting);
    }

    /// <summary>Starts the actual Admin API using the scenario's verified instruction snapshots.</summary>
    public WebApplicationFactory<ApiMarker> StartAdminApi(params IInterceptor[] interceptors) =>
        WebApplicationTestHost.Create<ApiMarker>(
            environment: Environments.Development,
            configuration: new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = ConnectionString,
                [ApiAuthenticationDefaults.AuthorityConfigurationKey] = ApiTestAuthentication.Authority,
                [ApiAuthenticationDefaults.IssuerConfigurationKey] = ApiTestAuthentication.Authority,
                [ClamAvMalwareScannerConfigurationKeys.DisabledConfigurationKey] = bool.TrueString,
                ["Payments:Enabled"] = bool.TrueString,
                ["Payments:BusinessTimeZone"] = "UTC",
            },
            configureTestServices: services =>
            {
                ApiTestAuthentication.ConfigureJwtBearer(services, Audience);
                services.RemoveAll<IHostedService>();
                services.Replace(ServiceDescriptor.Singleton(_protection));
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
                services.ConfigureDbContext<AdminWriteDbContext>(options => options.AddInterceptors(interceptors));
            });

    /// <summary>Authenticates an Admin API test client's synthetic user.</summary>
    public static void Authenticate(HttpClient client, string role) => ApiTestAuthentication.ConfigureAuthenticatedClient(client, Audience, role);

    /// <summary>Blocks staff member inserts until the returned lock is committed or disposed.</summary>
    public async Task<TableInsertLock> HoldStaffMemberInserts(CancellationToken ct) =>
        await TableInsertLock.Take(DataSource, ["staff.members"], ct);

    /// <summary>Reads the subjects of every staff member.</summary>
    public async Task<IReadOnlyList<string>> ReadStaffMemberSubjects(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(ConnectionString);
        await using var command = dataSource.CreateCommand("""SELECT "SubjectId" FROM staff.members ORDER BY "SubjectId";""");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var subjects = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            subjects.Add(reader.GetString(0));
        }

        return subjects;
    }

    /// <summary>Counts the stored staff directories.</summary>
    public async Task<long> CountStaffDirectories(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(ConnectionString);
        await using var command = dataSource.CreateCommand("SELECT count(*) FROM staff.directory;");
        return (long)(await command.ExecuteScalarAsync(ct) ?? 0L);
    }

    /// <summary>Builds an unverified euro account for the IBAN recipient used across payment tests, created at the scenario clock's current time.</summary>
    public PaymentAccount EurIbanAccount(string createdBy = "owner") =>
        PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, createdBy, Clock.GetUtcNow()).Value;

    /// <summary>Seeds a tour with an approved schedule and a 120 euro receipt against a 100 euro installment, leaving 20 euro of customer credit, and returns the booking, receipt and installment ids.</summary>
    public async Task<(Guid BookingId, Guid ReceiptId, Guid InstallmentId)> SeedCustomerCredit(CancellationToken ct)
    {
        var now = Clock.GetUtcNow();
        var tour = ViajantesTurismo.Admin.Testing.Behavior.EntityBuilders.BuildTour(new ViajantesTurismo.Admin.Testing.Behavior.TourOptions(
            Pricing: new ViajantesTurismo.Admin.Testing.Behavior.TourPricingOptions(Currency: Currency.Eur)));
        var booking = ViajantesTurismo.Admin.Testing.Behavior.BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var installment = ViajantesTurismo.Admin.Domain.Payments.PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var schedule = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", now).Value;
        tour.ApproveBookingPaymentSchedule(booking.Id, booking.FinancialHistory?.Version ?? 0, schedule,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var receipt = tour.RecordBookingReceipt(booking.Id, booking.FinancialHistory?.Version ?? 0,
            ViajantesTurismo.Admin.Domain.Payments.ReceiptSettlement.Create(Currency.Eur, 120m, 0m).Value, new DateOnly(2030, 1, 5), now,
            ViajantesTurismo.Admin.Domain.Tours.PaymentMethod.BankTransfer, "receipt", [ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(installment.Id, 100m).Value], "owner", now, new DateOnly(2030, 1, 5)).Value;
        var reconciliation = tour.DraftBookingReceiptReconciliation(booking.Id, booking.FinancialHistory?.Version ?? 0, receipt, 120m, null, [], "owner", now).Value;
        tour.ApproveBookingReceiptReconciliation(booking.Id, booking.FinancialHistory?.Version ?? 0, reconciliation,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.ExcessReceipt, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        await using var session = await OpenMigrated(ct);
        await session.Seed(tour, ct);
        return (booking.Id, receipt, installment.Id);
    }
    /// <summary>Seeds a booking whose history holds one receipt reversal, refund correction, approval withdrawal and allocation release, and returns the booking id.</summary>
    public async Task<Guid> SeedFinancialCorrections(CancellationToken ct)
    {
        var now = Clock.GetUtcNow();
        var tour = ViajantesTurismo.Admin.Testing.Behavior.EntityBuilders.BuildTour(new ViajantesTurismo.Admin.Testing.Behavior.TourOptions(
            Pricing: new ViajantesTurismo.Admin.Testing.Behavior.TourPricingOptions(Currency: Currency.Eur)));
        var booking = ViajantesTurismo.Admin.Testing.Behavior.BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var installment = ViajantesTurismo.Admin.Domain.Payments.PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var schedule = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", now).Value;
        tour.ApproveBookingPaymentSchedule(booking.Id, booking.FinancialHistory?.Version ?? 0, schedule,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var history = booking.FinancialHistory.ShouldNotBeNull();
        var receipt = RecordReceipt(tour, booking, installment, 120m, now);
        var reconciliation = history.DraftReconciliation(history.Version, receipt, 120m, null,
            [ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(installment.Id, 60m).Value], "owner", now).Value;
        history.ApproveReconciliation(history.Version, reconciliation,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.ExcessReceipt, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var quote = history.DraftQuote(history.Version, ViajantesTurismo.Admin.Domain.Payments.AgreedFxQuote.Create(Currency.Brl, 5m, "bank", "agreement", now, now.AddHours(1), now).Value, false, "owner", now).Value;
        history.ApproveQuote(history.Version, quote,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.QuoteAgreed, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var allocation = history.ExportState().Allocations.Single();
        var refund = tour.DraftBookingPaymentRefund(booking.Id, history.Version, receipt, 20m, 20m, 20m, null,
            [ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(allocation.Id, 10m).Value], "refund", now, "owner", now).Value;
        history.ApproveRefund(history.Version, refund,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.RefundPerformed, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        history.CorrectRefund(history.Version, refund,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.RefundRecordError, true).Value).IsSuccess.ShouldBeTrue();
        history.ReleaseAllocations(history.Version, [ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(allocation.Id, 5m).Value],
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.AllocationSelected, true).Value).IsSuccess.ShouldBeTrue();
        history.WithdrawApproval(history.Version, quote,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.ApprovalWithdrawn, true).Value).IsSuccess.ShouldBeTrue();
        var erroneous = RecordReceipt(tour, booking, installment, 10m, now);
        var erroneousSelection = ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(installment.Id, 10m).Value;
        var erroneousReconciliation = history.DraftReconciliation(history.Version, erroneous, 10m, null, [erroneousSelection], "owner", now).Value;
        history.ApproveReconciliation(history.Version, erroneousReconciliation,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.LateReceipt, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        history.ReverseReceipt(history.Version, erroneous,
            ViajantesTurismo.Admin.Domain.Payments.FinancialApproval.Create("owner", now, ViajantesTurismo.Admin.Domain.Payments.FinancialReason.ReceiptError, true).Value).IsSuccess.ShouldBeTrue();
        await using var session = await OpenMigrated(ct);
        await session.Seed(tour, ct);
        return booking.Id;
    }
    private static Guid RecordReceipt(ViajantesTurismo.Admin.Domain.Tours.Tour tour, ViajantesTurismo.Admin.Domain.Tours.Booking booking, ViajantesTurismo.Admin.Domain.Payments.PaymentInstallment installment, decimal gross, DateTimeOffset now) =>
        tour.RecordBookingReceipt(booking.Id, booking.FinancialHistory?.Version ?? 0,
            ViajantesTurismo.Admin.Domain.Payments.ReceiptSettlement.Create(Currency.Eur, gross, 0m).Value, new DateOnly(2030, 1, 5), now,
            ViajantesTurismo.Admin.Domain.Tours.PaymentMethod.BankTransfer, "receipt", [ViajantesTurismo.Admin.Domain.Payments.InstallmentAllocation.Create(installment.Id, Math.Min(gross, installment.Amount)).Value], "owner", now, new DateOnly(2030, 1, 5)).Value;
    /// <summary>Disposes payment protection and the test database.</summary>
    public async ValueTask DisposeAsync()
    {
        _protection.Dispose();
        await _database.DisposeAsync();
    }
}
