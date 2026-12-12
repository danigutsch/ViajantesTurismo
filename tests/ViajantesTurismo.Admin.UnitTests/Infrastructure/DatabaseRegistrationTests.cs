using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraitValues.DependencyInjectionCategory)]
public sealed class DatabaseRegistrationTests
{
    [Fact]
    public void Admin_infrastructure_names_one_shared_read_and_write_data_source()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForAdmin();

        // Act
        var poolNames = NpgsqlPoolMetricTagCapture.ObservePoolNames();

        // Assert
        poolNames.ShouldContain("admin");
        poolNames.ShouldNotContain("admin-write");
        poolNames.ShouldNotContain("admin-read");
        poolNames.ShouldNotContain("admin-tour-capacity-lock");
    }

    [Fact]
    public void Admin_worker_infrastructure_names_the_branding_transport_data_source()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForAdminWorker();

        // Act
        var poolNames = NpgsqlPoolMetricTagCapture.ObservePoolNames();

        // Assert
        poolNames.ShouldContain("admin-branding-transport");
    }

    [Fact]
    public void Catalog_infrastructure_names_the_default_and_lock_data_sources()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForCatalog();

        // Act
        var poolNames = NpgsqlPoolMetricTagCapture.ObservePoolNames();

        // Assert
        poolNames.ShouldContain("catalog");
        poolNames.ShouldContain("catalog-lock");
    }

    [Fact]
    public void Catalog_transport_infrastructure_names_its_data_source()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForCatalogTransport();

        // Act
        var poolNames = NpgsqlPoolMetricTagCapture.ObservePoolNames();

        // Assert
        poolNames.ShouldContain("catalog-integration-transport");
    }

    [Fact]
    public void Branding_infrastructure_names_its_data_source()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForBranding();

        // Act
        var poolNames = NpgsqlPoolMetricTagCapture.ObservePoolNames();

        // Assert
        poolNames.ShouldContain("branding");
    }

    [Fact]
    public void Admin_contexts_never_replay_a_failed_unit_of_work()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForAdmin();

        // Act
        var writeRetries = scenario.RetriesOnFailure<AdminWriteDbContext>();
        var readRetries = scenario.RetriesOnFailure<AdminReadDbContext>();

        // Assert
        writeRetries.ShouldBeFalse();
        readRetries.ShouldBeFalse();
    }

    [Fact]
    public void Admin_worker_contexts_never_replay_a_failed_unit_of_work()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForAdminWorker();

        // Act
        var writeRetries = scenario.RetriesOnFailure<AdminWriteDbContext>();
        var transportRetries = scenario.RetriesOnFailure<AdminBrandingTransportDbContext>();

        // Assert
        writeRetries.ShouldBeFalse();
        transportRetries.ShouldBeFalse();
    }

    [Fact]
    public void Catalog_context_never_replays_a_failed_unit_of_work()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForCatalog();

        // Act
        var retries = scenario.RetriesOnFailure<CatalogDbContext>();

        // Assert
        retries.ShouldBeFalse();
    }

    [Fact]
    public void Catalog_transport_context_never_replays_a_failed_unit_of_work()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForCatalogTransport();

        // Act
        var retries = scenario.RetriesOnFailure<CatalogIntegrationTransportDbContext>();

        // Assert
        retries.ShouldBeFalse();
    }

    [Fact]
    public void Branding_context_never_replays_a_failed_unit_of_work()
    {
        // Arrange
        using var scenario = DatabaseRegistrationScenario.ForBranding();

        // Act
        var retries = scenario.RetriesOnFailure<BrandingDbContext>();

        // Assert
        retries.ShouldBeFalse();
    }
}
