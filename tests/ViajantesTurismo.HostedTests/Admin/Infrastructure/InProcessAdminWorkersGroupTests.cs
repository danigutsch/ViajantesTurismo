using SharedKernel.IntegrationTesting;
using SharedKernel.Testing;
using ViajantesTurismo.HostedTests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure;

/// <summary>
/// Pins that the Admin runtime workers start inside the test process only in their collection, so no other test's worker reaches
/// the process-wide scheduling gauge that a maintenance test reads.
/// </summary>
[Trait(TestTraitNames.CategoryName, IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class InProcessAdminWorkersGroupTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_test_outside_the_worker_collection_cannot_create_the_durable_maintenance_host()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);

        // Act
        Func<object> create = scenario.CreateDurableMaintenanceHost;
        var refused = create.ShouldThrow<InvalidOperationException>();

        // Assert
        refused.Message.ShouldContain(InProcessAdminWorkersGroup.Name, StringComparison.Ordinal);
    }
}
