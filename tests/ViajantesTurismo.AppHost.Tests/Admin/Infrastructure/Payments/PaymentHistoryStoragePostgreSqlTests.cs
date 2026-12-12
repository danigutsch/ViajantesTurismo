using Npgsql;
using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Verifies the storage rules that keep stored payment records and their audit evidence tamper-evident.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.PaymentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class PaymentHistoryStoragePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData("""UPDATE "PaymentAudits" SET "ActorId" = 'changed';""", "Payment records and audit evidence are append-only.")]
    [InlineData("""DELETE FROM "PaymentAudits";""", "Payment records and audit evidence are append-only.")]
    [InlineData("""UPDATE "PaymentAccounts" SET "Revision" = "Revision" + 1;""", "Payment record versions must advance.")]
    public async Task Stored_payment_records_reject_a_rewrite_that_bypasses_the_domain(string change, string message)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlPaymentScenario.Create(fixture, ct);
        await using var session = scenario.Open();
        await session.Migrate(ct);
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", scenario.Clock.GetUtcNow()).Value;
        await session.SeedAccount(account, ct);
        _ = await session.Accounts.GetSensitiveDetails(account.Id, "admin", ct);
        var recordedAudits = await session.AuditCount(ct);
        await using var dataSource = NpgsqlDataSource.Create(scenario.ConnectionString);
        await using var command = dataSource.CreateCommand(change);

        // Act
        Func<Task> write = () => command.ExecuteNonQueryAsync(ct);
        var rejected = await write.ShouldThrow<PostgresException>();
        var retainedAudits = await session.AuditCount(ct);

        // Assert
        rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rejected.MessageText.ShouldBe(message);
        recordedAudits.ShouldBeGreaterThan(0);
        retainedAudits.ShouldBe(recordedAudits);
    }
}
