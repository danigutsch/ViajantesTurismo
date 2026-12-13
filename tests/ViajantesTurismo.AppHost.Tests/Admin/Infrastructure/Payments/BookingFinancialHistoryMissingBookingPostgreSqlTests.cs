using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Verifies financial history reads for a booking the database does not hold.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class BookingFinancialHistoryMissingBookingPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Financial_reads_for_an_unknown_booking_return_nothing_and_record_no_sensitive_access()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        _ = await BookingFinancialHistoryFixture.Seed(scenario, ct);
        await using var reader = scenario.Open();
        var unknownBooking = Guid.CreateVersion7();
        var initialAudits = await reader.AuditCount(ct);

        // Act
        var masked = await reader.Financials.GetByBookingId(unknownBooking, ct);
        var sensitive = await reader.Financials.GetSensitiveDetails(unknownBooking, "finance-reader", ct);

        // Assert
        masked.ShouldBeNull();
        sensitive.ShouldBeNull();
        await using var restarted = scenario.Open();
        var finalAudits = await restarted.AuditCount(ct);
        finalAudits.ShouldBe(initialAudits);
    }
}
