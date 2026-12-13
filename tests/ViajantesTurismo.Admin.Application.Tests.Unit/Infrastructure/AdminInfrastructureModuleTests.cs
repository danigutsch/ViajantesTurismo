using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Results;
using SharedKernel.Testing.Messaging;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraitValues.DependencyInjectionCategory)]
public sealed class AdminInfrastructureModuleTests
{
    private const string AuditActor = "staff-subject-7f3a";

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public void AddInfrastructure_gates_sensitive_logging_for_admin_contexts(string environmentName, bool expected)
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule(environmentName);

        // Act
        var writeSensitiveLogging = services.IsSensitiveDataLoggingEnabled<AdminWriteDbContext>();
        var readSensitiveLogging = services.IsSensitiveDataLoggingEnabled<AdminReadDbContext>();

        // Assert
        writeSensitiveLogging.ShouldBe(expected);
        readSensitiveLogging.ShouldBe(expected);
    }

    [Fact]
    [TestFocus(TestFocus.Security)]
    public void AddInfrastructure_registers_npgsql_tracing_and_metrics()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule();

        // Act
        var sourceEnabled = services.IsActivitySourceEnabled("Npgsql");
        var hasMeterProvider = services.HasMeterProvider();

        // Assert
        sourceEnabled.ShouldBeTrue();
        hasMeterProvider.ShouldBeTrue();
    }

    [Fact]
    public void AddInfrastructure_shares_the_write_context_with_the_transaction_behavior()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule();

        // Act
        var transactionContext = services.TransactionContext;

        // Assert
        transactionContext.ShouldBeSameAs(services.WriteContext);
    }

    [Fact]
    public async Task Registered_audit_sinks_refuse_an_entry_outside_an_admin_save()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule();
        var ct = TestContext.Current.CancellationToken;
        var retirement = new TourRetirementAuditRecord(Guid.CreateVersion7(), Guid.CreateVersion7(), AuditActor, DateTime.UnixEpoch, ResultStatus.Ok);
        var staffChange = new StaffDirectoryAuditRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), StaffDirectoryChange.Initialized, AuditActor, 1, DateTime.UnixEpoch);
        var subjectRequest = new SubjectRequestAuditRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), SubjectRequestAction.Opened, SubjectRequestStatus.AwaitingVerification, AuditActor, null, null, null, null, null,
            DateTime.UnixEpoch);

        // Act
        var appendRetirement = () => services.GetAuditTrailSink<TourRetirementAuditRecord>().Append(retirement, ct).AsTask();
        var appendStaffChange = () => services.GetAuditTrailSink<StaffDirectoryAuditRecord>().Append(staffChange, ct).AsTask();
        var appendSubjectRequest = () => services.GetAuditTrailSink<SubjectRequestAuditRecord>().Append(subjectRequest, ct).AsTask();

        // Assert
        _ = await appendRetirement.ShouldThrow<InvalidOperationException>();
        _ = await appendStaffChange.ShouldThrow<InvalidOperationException>();
        _ = await appendSubjectRequest.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void AddApplication_requires_an_integration_event_outbox_to_resolve_domain_dispatching()
    {
        using var services = AdminInfrastructureModuleTestServices.CreateWithoutOutbox();
        Func<object?> resolveDispatcher = () => services.Dispatcher;

        var exception = resolveDispatcher.ShouldThrow<InvalidOperationException>();

        exception.Message.ShouldContain(nameof(IDomainEventIntegrationEventOutbox), StringComparison.Ordinal);
    }

    [Fact]
    public void Integration_event_outbox_composes_generated_domain_dispatching_dependencies()
    {
        using var services = AdminInfrastructureModuleTestServices.CreateWithOutboxModule();

        var dispatcher = services.Dispatcher;

        dispatcher.ShouldNotBeNull();
    }

    [Fact]
    public void Admin_write_context_resolves_with_composed_modules()
    {
        using var services = AdminInfrastructureModuleTestServices.CreateWithWriteContext();

        var dbContext = services.WriteContext;

        dbContext.ShouldNotBeNull();
    }

    [Fact]
    public void Integration_event_outbox_preserves_an_existing_outbox_registration()
    {
        var outbox = new CapturingIntegrationEventOutbox();
        using var services = AdminInfrastructureModuleTestServices.CreateWithOutbox(outbox);

        var registeredOutbox = services.Outbox;

        registeredOutbox.ShouldBeSameAs(outbox);
    }

    [Fact]
    public void Integration_event_outbox_does_not_register_inbox_idempotency()
    {
        // Arrange
        using var serviceProvider = AdminInfrastructureModuleTestServices.CreateWithOutboxModule();

        // Act
        var idempotencyStore = serviceProvider.IdempotencyStore;
        var configurations = serviceProvider.DbContextConfigurations
            .Select(static configuration => configuration.GetType().Name)
            .ToArray();

        // Assert
        idempotencyStore.ShouldBeNull();
        configurations.ShouldNotContain("IdempotencyDbContextConfiguration`1");
    }

    [Fact]
    public void Admin_write_context_model_does_not_include_an_inbox_table()
    {
        // Arrange
        using var serviceProvider = AdminInfrastructureModuleTestServices.CreateWithWriteContext();
        var dbContext = serviceProvider.WriteContext;

        // Act
        var entityTypeNames = dbContext.Model.GetEntityTypes()
            .Select(static entityType => entityType.ClrType.Name)
            .ToArray();

        // Assert
        entityTypeNames.ShouldNotContain("IdempotencyEntryEntity");
    }

    [Fact]
    public void AddInfrastructure_registers_admin_runtime_services()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule();

        // Act
        var unitOfWork = services.UnitOfWork;
        var queryService = services.QueryService;
        var tourStore = services.TourStore;
        var customerStore = services.CustomerStore;
        var documentStore = services.DocumentStore;
        var outbox = services.Outbox;
        var idempotencyStore = services.IdempotencyStore;
        var brandingProjectionStore = services.BrandingProjectionStore;
        var brandingRecoveryActionStore = services.BrandingRecoveryActionStore;
        var hostedServices = services.HostedServices;

        // Assert
        unitOfWork.ShouldBeOfType<AdminWriteDbContext>();
        queryService.ShouldBeOfType<QueryService>();
        tourStore.ShouldBeOfType<TourStore>();
        customerStore.ShouldBeOfType<CustomerStore>();
        documentStore.ShouldBeOfType<DocumentStore>();
        outbox.ShouldNotBeNull();
        idempotencyStore.ShouldNotBeNull();
        brandingProjectionStore.ShouldBeOfType<EfBrandingProjectionStore>();
        brandingRecoveryActionStore.ShouldBeOfType<EfBrandingRecoveryActionStore>();
        hostedServices.OfType<DurableDocumentMaintenanceHostedService>().ShouldHaveSingleItem();
        services.HasOutboxRelay.ShouldBeTrue();
    }

    [Fact]
    public void Admin_stores_are_resolved_with_scoped_lifetime()
    {
        // Arrange
        using var serviceProvider = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule();

        // Act
        var hasScopedLifetime = serviceProvider.TourStoreHasScopedLifetime();

        // Assert
        hasScopedLifetime.ShouldBeTrue();
    }

    [Fact]
    public void AddInfrastructure_preserves_a_supplied_tour_store()
    {
        // Arrange
        var suppliedStore = new FakeTourStore();
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule(tourStore: suppliedStore);

        // Act
        var tourStore = services.TourStore;

        // Assert
        tourStore.ShouldBeSameAs(suppliedStore);
    }

    [Fact]
    public void AddInfrastructure_preserves_a_supplied_customer_store()
    {
        // Arrange
        var suppliedStore = new FakeCustomerStore();
        using var services = AdminInfrastructureModuleTestServices.CreateWithInfrastructureModule(customerStore: suppliedStore);

        // Act
        var customerStore = services.CustomerStore;

        // Assert
        customerStore.ShouldBeSameAs(suppliedStore);
    }

    [Fact]
    public void Tour_persistence_requires_the_admin_write_context()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithTourPersistenceOnly();
        Action resolveStore = () => _ = services.TourStore;

        // Act
        var error = resolveStore.ShouldThrow<InvalidOperationException>();

        // Assert
        error.Message.ShouldContain(nameof(AdminWriteDbContext), StringComparison.Ordinal);
    }

    [Fact]
    public void Explicit_OpenApi_generation_registration_omits_admin_background_workers()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithOpenApiBuildGenerationInfrastructureModule();

        // Act
        var hostedServices = services.HostedServices;

        // Assert
        hostedServices.ShouldNotContain(service => service is DurableDocumentMaintenanceHostedService);
        services.HasOutboxRelay.ShouldBeFalse();
    }

    [Fact]
    public void AddAdminDatabaseInitialization_registers_development_data_initializer_without_outbox_relay()
    {
        // Arrange
        using var services = AdminInfrastructureModuleTestServices.CreateWithDatabaseInitializationModule();

        // Act
        var initializer = services.Initializer;
        var outbox = services.Outbox;
        var dispatcher = services.Dispatcher;
        var hostedServices = services.HostedServices;

        // Assert
        initializer.ShouldNotBeNull();
        outbox.ShouldNotBeNull();
        dispatcher.ShouldNotBeNull();
        hostedServices.ShouldNotContain(service => service.GetType().IsGenericType
            && service.GetType().GetGenericTypeDefinition().Name == "IntegrationEventOutboxRelayHostedService`1"
            && service.GetType().GenericTypeArguments.ShouldHaveSingleItem() == typeof(AdminWriteDbContext));
    }
}
