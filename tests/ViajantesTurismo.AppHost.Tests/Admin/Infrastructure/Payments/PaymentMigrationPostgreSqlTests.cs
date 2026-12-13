using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentMigrationPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Receipt_calendar_date_and_method_survive_encrypted_persistence_and_restart()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var now = scenario.Clock.GetUtcNow();
        var date = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);
        var result = tour.RecordBookingReceipt(booking.Id, 0,
            ViajantesTurismo.Admin.Domain.Payments.ReceiptSettlement.Create(Currency.Eur, 123.45m, 1m).Value,
            date, now, PaymentMethod.Cash, "calendar-receipt", [], "operator", now, DateOnly.FromDateTime(now.UtcDateTime));
        result.IsSuccess.ShouldBeTrue();
        await session.Seed(tour, ct);

        // Act
        await using var restarted = scenario.Open();
        var persistedHistory = await restarted.Financials.GetByBookingId(booking.Id, ct);
        var history = persistedHistory.ShouldNotBeNull();

        // Assert
        var receipt = history.Receipts.ShouldHaveSingleItem();
        receipt.Id.ShouldBe(result.Value);
        receipt.PaymentDate.ShouldBe(date);
        receipt.Method.ShouldBe(ViajantesTurismo.Admin.Contracts.Application.PaymentMethodDto.Cash);
        receipt.CreatedBy.ShouldBe("operator");
        receipt.ApprovedEuroCredit.ShouldBe(0m);
        receipt.PendingReconciliation.ShouldBeTrue();
    }

    [Fact]
    public async Task Rollback_refuses_to_delete_protected_financial_records()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", scenario.Clock.GetUtcNow()).Value;
        await session.SeedAccount(account, ct);

        // Act
        var rollback = () => session.Migrate(ct, Migration.InitialDatabase);
        var rejected = await rollback.ShouldThrow<PostgresException>();

        // Assert
        rejected.SqlState.ShouldBe("P0001");
        var retainedAccountCount = await session.AccountCount(ct);
        retainedAccountCount.ShouldBe(1);
        var retained = await session.Accounts.GetById(account.Id, ct);
        retained.ShouldNotBeNull();
        retained.Version.ShouldBe(account.Version);
    }
}
