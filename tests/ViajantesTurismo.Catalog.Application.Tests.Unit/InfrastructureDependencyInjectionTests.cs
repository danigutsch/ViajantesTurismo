using SharedKernel.ObjectStorage;
using SharedKernel.ObjectStorage.FileSystem;
using SharedKernel.ObjectStorage.S3;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using SharedKernel.Testing;
using SharedKernel.EventSourcing;
using SharedKernel.EventSourcing.Npgsql;
using SharedKernel.MalwareScanning;
using Npgsql;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.PublicContent;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Infrastructure.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Trait(TestTraitNames.CategoryName, TestTraitValues.DependencyInjectionCategory)]
public sealed class InfrastructureDependencyInjectionTests
{
    [Fact]
    public void Catalog_infrastructure_preserves_consumer_clock_registration()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2030, 2, 3, 14, 0, 0, TimeSpan.Zero));
        // Act
        using var scenario = CatalogInfrastructureTestServices.CreateScenario(services => services.AddSingleton<TimeProvider>(clock));

        // Assert
        scenario.Resolve<TimeProvider>().ShouldBeSameAs(clock);
    }

    [Fact]
    public void Catalog_infrastructure_preserves_consumer_read_model_registration()
    {
        // Arrange
        var store = new StubCatalogTourReadModelStore();

        // Act
        using var scenario = CatalogInfrastructureTestServices.CreateScenario(services => services.AddSingleton<ICatalogTourReadModelStore>(store));

        // Assert
        scenario.Resolve<ICatalogTourReadModelStore>().ShouldBeSameAs(store);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public void Catalog_worker_gates_sensitive_logging_for_catalog_and_transport_contexts(string environmentName, bool expected)
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateWorkerScenario(environmentName);

        // Act
        var catalogSensitiveLogging = scenario.IsSensitiveDataLoggingEnabled<CatalogDbContext>();
        var transportSensitiveLogging = scenario.IsSensitiveDataLoggingEnabled<CatalogIntegrationTransportDbContext>();

        // Assert
        catalogSensitiveLogging.ShouldBe(expected);
        transportSensitiveLogging.ShouldBe(expected);
    }

    [Fact]
    public void AddCatalogInfrastructure_registers_catalog_services()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateScenario();

        // Act

        // Assert
        scenario.Resolve<CatalogDbContext>().ShouldBeRegistered();
        scenario.ResolveInTwoScopes<NpgsqlDataSource>().ShouldBeShared();
        scenario.Resolve<IPublicContentStore>().ShouldBeOfType<EfPublicContentStore>();
        scenario.Resolve<ICatalogTourReadModelStore>().ShouldBeOfType<EfCatalogTourReadModelStore>();
        scenario.Resolve<IPublicMediaImageStore>().ShouldBeOfType<EfPublicMediaImageStore>();
        scenario.Resolve<IObjectStore>().ShouldBeOfType<FileSystemObjectStore>();
        scenario.Resolve<IMediaUploadValidator>().ShouldBeOfType<MediaUploadValidator>();
        scenario.Resolve<MediaImageUploadIntake>().ShouldBeRegistered();
        scenario.Resolve<MediaObjectReconciliationService>().ShouldBeRegistered();
        scenario.Resolve<IEventSerializer>().ShouldBeOfType<RegisteredEventSerializer>();
        scenario.Resolve<IEventStore>().ShouldBeOfType<CatalogEventStore>();
        scenario.Resolve<IProjectionCheckpointStore>().ShouldBeOfType<PostgreSqlProjectionCheckpointStore>();
        scenario.ResolveAll<IProjection>().ShouldIncludeExactlyOne<IProjection, CatalogTourReadModelProjection>();
        scenario.Resolve<ProjectionRunner>().ShouldBeRegistered();
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public void AddCatalogInfrastructure_rejects_missing_durable_media_storage_in_production()
    {
        // Arrange
        Action action = CatalogInfrastructureTestServices.AddProductionInfrastructureWithoutMediaStorage;

        // Act
        var exception = action.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe(
            $"Catalog durable media object storage requires configuration section '{MediaObjectStorageConfiguration.SectionName}'.");
    }

    [Fact]
    public void AddCatalogInfrastructure_allows_explicitly_disabled_development_scanning()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateDevelopmentScenario();

        // Act

        // Assert
        scenario.Resolve<DbContextOptions<CatalogDbContext>>().ShouldBeRegistered();
        scenario.Resolve<IMalwareScanner>().ShouldBeRegistered();
    }

    [Fact]
    public void AddCatalogInfrastructure_uses_clamav_when_development_configures_it()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateConfiguredDevelopmentScenario();

        // Act
        var scanner = scenario.Resolve<IMalwareScanner>();

        // Assert
        // WHY: the scanner type is internal to the shared kernel, so the registered implementation is identified by name.
        scanner.ShouldBeRegistered().GetType().Name.ShouldBe("ClamAvMalwareScanner");
    }

    [Fact]
    public void AddCatalogInfrastructure_uses_singleton_seaweedfs_store_when_storage_is_configured()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateSeaweedFsScenario();

        // Act

        // Assert
        scenario.Resolve<IObjectStore>().ShouldBeOfType<S3ObjectStore>();
        scenario.ResolveInTwoScopes<IObjectStore>().ShouldBeShared();
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public void Seaweedfs_storage_registers_object_storage_tracing_and_aws_metrics()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateSeaweedFsScenario();
        _ = scenario.Require<TracerProvider>();
        _ = scenario.Require<MeterProvider>();
        using var activitySource = new ActivitySource(S3ObjectStoreTelemetry.Name);

        // Act
        using var activity = activitySource.StartActivity("object_storage.put", ActivityKind.Client);

        // Assert
        activity.ShouldNotBeNull();
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public void Catalog_persistence_registers_npgsql_tracing_and_metrics()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateScenario();
        _ = scenario.Require<TracerProvider>();
        _ = scenario.Require<MeterProvider>();
        using var activitySource = new ActivitySource("Npgsql");

        // Act
        using var activity = activitySource.StartActivity("postgresql.query", ActivityKind.Client);

        // Assert
        activity.ShouldNotBeNull();
    }

    [Fact]
    public void The_catalog_model_owns_its_outbox_and_transport_tables()
    {
        // Arrange
        using var scenario = CatalogInfrastructureTestServices.CreateScenario();

        // Act

        // Assert
        var catalogDbContext = scenario.Require<CatalogDbContext>();
        scenario.ResolveInTwoScopes<NpgsqlDataSource>().ShouldBeShared();
        var designTimeModel = catalogDbContext.GetService<IDesignTimeModel>().Model;
        var outboxEntity = designTimeModel.GetEntityTypes().SingleOrDefault(
            entity => entity.FindAnnotation("Relational:TableName")?.Value?.Equals("outbox_messages") == true);
        var transportEntity = designTimeModel.GetEntityTypes().SingleOrDefault(
            entity => entity.FindAnnotation("Relational:TableName")?.Value?.Equals("transport_messages") == true);
        var mappedOutboxEntity = outboxEntity
            ?? throw new InvalidOperationException("The integration-event outbox entity is not mapped.");
        var mappedTransportEntity = transportEntity
            ?? throw new InvalidOperationException("The integration-event transport entity is not mapped.");

        mappedOutboxEntity.FindAnnotation("Relational:Schema").ShouldNotBeNull().Value.ShouldBe("messaging");
        mappedTransportEntity.FindAnnotation("Relational:Schema").ShouldNotBeNull().Value.ShouldBe("messaging");
        mappedTransportEntity.IsTableExcludedFromMigrations().ShouldBeFalse();
    }
}
