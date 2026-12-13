using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure.Messaging;

/// <summary>Protects the rule that no relay stores an exception message, which can contain payload or personal data.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
[TestFocus(TestFocus.Security)]
public sealed class OutboxPublishErrorPrivacyPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string PersonalData = "Delivery failed for traveller@example.test";

    [Fact]
    public async Task Admin_relay_stores_only_the_type_of_a_publish_exception()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);

        // Act
        var error = await OutboxPublishFailureScenario.ReadStoredError<AdminWriteDbContext>(
            database.ConnectionString, "messaging.outbox_messages", PersonalData,
            static builder => builder.AddInfrastructure(addRuntimeBackgroundServices: true), ct);

        // Assert
        error.ShouldBe("System.InvalidOperationException");
    }

    [Fact]
    public async Task Branding_relay_stores_only_the_type_of_a_publish_exception()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);

        // Act
        var error = await OutboxPublishFailureScenario.ReadStoredError<BrandingDbContext>(
            database.ConnectionString, "branding.outbox_messages", PersonalData,
            static builder => builder.AddBrandingInfrastructure(addOutboxRelay: true), ct);

        // Assert
        error.ShouldBe("System.InvalidOperationException");
    }

    [Fact]
    public async Task Catalog_relay_stores_only_the_type_of_a_publish_exception()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);

        // Act
        var error = await OutboxPublishFailureScenario.ReadStoredError<CatalogDbContext>(
            database.ConnectionString, "messaging.outbox_messages", PersonalData,
            static builder => builder.AddCatalogInfrastructure(addOutboxRelay: true), ct);

        // Assert
        error.ShouldBe("System.InvalidOperationException");
    }
}
