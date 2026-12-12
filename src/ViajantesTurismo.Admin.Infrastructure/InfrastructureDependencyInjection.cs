using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.AuditTrail;
using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using SharedKernel.Domain.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Idempotency.EntityFrameworkCore;
using SharedKernel.Mediator.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Npgsql;
using SharedKernel.OpenApi;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Application.Tours;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Staff;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Branding;
using ViajantesTurismo.Admin.Infrastructure.Customers;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.DispositionHolds;
using ViajantesTurismo.Admin.Infrastructure.Operations;
using ViajantesTurismo.Admin.Infrastructure.Tours;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>
/// Provides extension methods for setting up the Infrastructure layer services in the application.
/// </summary>
public static class InfrastructureDependencyInjection
{
    private const string AdminDataSourceName = "admin";
    private const string BrandingTransportDataSourceName = "admin-branding-transport";

    /// <summary>
    /// Applies Admin migrations from the dedicated database initialization application.
    /// </summary>
    /// <param name="serviceProvider">The service provider containing the Admin write context.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="true"/> after migrating; <see langword="false"/> when the context is not relational.</returns>
    public static async Task<bool> MigrateAdminDatabase(this IServiceProvider serviceProvider, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        return await serviceProvider.ApplyMigrations<AdminWriteDbContext>(ct);
    }

    /// <summary>
    /// Lists the Admin migrations of this build that the database history does not record, without writing to the database.
    /// </summary>
    /// <param name="serviceProvider">The service provider containing the Admin write context.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The pending migration identifiers in order; empty when none is pending or the context is not relational.</returns>
    public static async Task<IReadOnlyList<string>> FindPendingAdminMigrations(this IServiceProvider serviceProvider, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var context = serviceProvider.GetRequiredService<AdminWriteDbContext>();
        return context.Database.IsRelational() ? [.. await context.Database.GetPendingMigrationsAsync(ct)] : [];
    }

    /// <summary>
    /// Adds the Infrastructure layer services to the application builder.
    /// </summary>
    /// <param name="builder">The application builder to configure.</param>
    /// <typeparam name="TApplicationBuilder">The type of the application builder, constrained to <see cref="IHostApplicationBuilder"/>.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TApplicationBuilder AddInfrastructure<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        return builder.AddInfrastructure(addRuntimeBackgroundServices: null);
    }

    /// <summary>
    /// Adds Infrastructure layer services with an explicit runtime background-service registration choice.
    /// </summary>
    /// <param name="builder">The application builder to configure.</param>
    /// <param name="addRuntimeBackgroundServices">Whether to register runtime hosted services. When omitted, trusted OpenAPI generation omits them.</param>
    /// <typeparam name="TApplicationBuilder">The type of the application builder, constrained to <see cref="IHostApplicationBuilder"/>.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TApplicationBuilder AddInfrastructure<TApplicationBuilder>(
        this TApplicationBuilder builder,
        bool? addRuntimeBackgroundServices)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddAdminWriteDbContext();
        builder.AddAdminReadDbContext();

        builder.Services.AddSingleton<PaymentProtection>();
        builder.Services.AddHostedService<PaymentProtectionStartupCheck>();
        builder.Services.AddScoped<IAfterRollback<DownloadPaymentInstructionsCommand, Result<FinalizedDocumentArtifact>>, PaymentInstructionDownloadRollbackAudit>();
        builder.Services.AddSingleton(sp =>
        {
            var enabled = bool.TryParse(builder.Configuration["Payments:Enabled"], out var configured) && configured;
            var zone = builder.Configuration["Payments:BusinessTimeZone"];
            if (enabled && string.IsNullOrWhiteSpace(zone))
            {
                throw new InvalidOperationException("Payments require an explicit business time zone.");
            }
            return new PaymentBusinessCalendar(sp.GetRequiredService<TimeProvider>(), TimeZoneInfo.FindSystemTimeZoneById(zone ?? "UTC"));
        });
        builder.Services.AddScoped<PaymentHistoryStore>();
        builder.Services.AddScoped<IPaymentHistoryStore>(sp => sp.GetRequiredService<PaymentHistoryStore>());
        builder.Services.AddScoped<IPaymentAccountStore, PaymentAccountStore>();
        builder.Services.AddScoped<IPaymentAccountQueryService, PaymentAccountQueryService>();
        builder.Services.AddScoped<IPaymentFinancialQueryService, PaymentFinancialQueryService>();
        builder.Services.AddScoped<IPaymentInstructionStore, PaymentInstructionStore>();
        builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<AdminWriteDbContext>());
        builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AdminWriteDbContext>());
        builder.Services.AddScoped<QueryService>();
        builder.Services.AddScoped<IQueryService>(sp => sp.GetRequiredService<QueryService>());
        builder.Services.AddScoped<IDocumentSourceQuery>(sp => sp.GetRequiredService<QueryService>());
        builder.Services.AddScoped<IMessagingHealthQuery, MessagingHealthQuery>();
        builder.Services.AddScoped<ICatalogDeliveryQuery, CatalogDeliveryQuery>();
        builder.Services.AddScoped<IOutboxDeliveryQuery, OutboxDeliveryQuery>();
        builder.Services.AddScoped<IDocumentQueryService, DocumentQueryService>();
        builder.Services.AddTourPersistence();
        builder.Services.TryAddScoped<ICustomerStore, CustomerStore>();
        builder.Services.AddScoped<IStaffDirectoryStore, StaffDirectoryStore>();
        builder.Services.AddScoped<IStaffDirectoryQuery, StaffDirectoryQuery>();
        builder.Services.AddScoped<ISubjectRequestCaseStore, SubjectRequestCaseStore>();
        builder.Services.AddScoped<ISubjectRecordStore, SubjectRecordStore>();
        builder.Services.AddScoped<ISubjectRequestQuery, SubjectRequestQuery>();
        builder.Services.AddScoped<IDocumentStore, DocumentStore>();
        builder.Services.AddScoped<IDocumentAuditStore, DocumentAuditStore>();
        builder.Services.AddSingleton<DocumentOperationTelemetry>();
        builder.Services.AddScoped<IDocumentIdempotencyClaimStore, DocumentIdempotencyClaimStore>();
        builder.Services.AddScoped<IAfterRollback<BeginDocumentReviewCommand, Result>, DocumentRejectionRollbackAudit<BeginDocumentReviewCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<RequestDocumentChangesCommand, Result>, DocumentRejectionRollbackAudit<RequestDocumentChangesCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<AcknowledgeDocumentChangesCommand, Result>, DocumentRejectionRollbackAudit<AcknowledgeDocumentChangesCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<UpdateDocumentFieldCommand, Result>, DocumentRejectionRollbackAudit<UpdateDocumentFieldCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<ApproveDocumentCommand, Result>, DocumentRejectionRollbackAudit<ApproveDocumentCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<FinalizeDocumentCommand, Result>, DocumentRejectionRollbackAudit<FinalizeDocumentCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<VoidDocumentCommand, Result>, DocumentRejectionRollbackAudit<VoidDocumentCommand, Result>>();
        builder.Services.AddScoped<IAfterRollback<GenerateContractDraftCommand, Result<Guid>>, DocumentRejectionRollbackAudit<GenerateContractDraftCommand, Result<Guid>>>();
        builder.Services.AddScoped<IAfterRollback<GeneratePartnerBriefingCommand, Result<Guid>>, DocumentRejectionRollbackAudit<GeneratePartnerBriefingCommand, Result<Guid>>>();
        builder.Services.AddScoped<IAfterRollback<GenerateTourPresentationCommand, Result<Guid>>, DocumentRejectionRollbackAudit<GenerateTourPresentationCommand, Result<Guid>>>();
        builder.Services.AddScoped<IAfterRollback<RegenerateDocumentDraftCommand, Result<Guid>>, DocumentRejectionRollbackAudit<RegenerateDocumentDraftCommand, Result<Guid>>>();
        builder.Services.AddScoped<IAfterRollback<PlaceDocumentHoldCommand, Result<Hold>>, DocumentRejectionRollbackAudit<PlaceDocumentHoldCommand, Result<Hold>>>();
        builder.Services.AddScoped<IAfterRollback<ReleaseDocumentHoldCommand, Result<Hold>>, DocumentRejectionRollbackAudit<ReleaseDocumentHoldCommand, Result<Hold>>>();
        builder.Services.AddScoped<IAfterRollback<ApproveDocumentHoldReleaseCommand, Result<Hold>>, DocumentRejectionRollbackAudit<ApproveDocumentHoldReleaseCommand, Result<Hold>>>();
        builder.Services.AddScoped<IAfterRollback<WithdrawDocumentHoldReleaseCommand, Result<Hold>>, DocumentRejectionRollbackAudit<WithdrawDocumentHoldReleaseCommand, Result<Hold>>>();
        builder.Services.AddScoped<IAfterRollback<ExportDocumentDispositionHistoryCommand, Result<DocumentDispositionHistoryExportDto>>, DocumentRejectionRollbackAudit<ExportDocumentDispositionHistoryCommand, Result<DocumentDispositionHistoryExportDto>>>();
        builder.Services.AddScoped<IAfterRollback<ReplayDocumentDispositionHistoryExportCommand, Result<GetDocumentDispositionReplayDto>>, DocumentRejectionRollbackAudit<ReplayDocumentDispositionHistoryExportCommand, Result<GetDocumentDispositionReplayDto>>>();
        builder.Services.AddScoped<IDocumentPurgeEvidenceStore, DocumentPurgeEvidenceStore>();
        builder.Services.AddScoped<IDocumentDispositionHistoryStore, DocumentDispositionHistoryStore>();
        builder.Services.AddScoped<IDocumentRestoreReplayTarget, DocumentRestoreReplayTarget>();
        builder.Services.AddScoped<IReadCommittedTransaction>(sp => sp.GetRequiredService<AdminWriteDbContext>());
        builder.Services.AddScoped<IDocumentHoldQuery, DocumentHoldQuery>();
        builder.Services.AddScoped<IDocumentHoldReleaseStore, DocumentHoldReleaseStore>();
        builder.Services.AddScoped<IDocumentIdempotencyRetentionStore, DocumentIdempotencyRetentionStore>();
        builder.Services.AddScoped<IBrandingProjectionStore, EfBrandingProjectionStore>();
        builder.Services.AddScoped<IBrandingRecoveryActionStore, EfBrandingRecoveryActionStore>();
        AddAdminTourIntegrationEventContracts(builder.Services);
        builder.Services.AddDomainEventProcessing();
        builder.Services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        builder.Services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);

        var shouldAddRuntimeBackgroundServices = addRuntimeBackgroundServices
            ?? !OpenApiGenerationMode.IsEnabled(builder.Environment);
        builder.AddAdminRuntimeBackgroundServices(shouldAddRuntimeBackgroundServices);
        builder.Services.AddScoped(services =>
            new DocumentMaintenanceHistoryQuery(services.GetRequiredService<AdminReadDbContext>(),
                services.GetRequiredService<PostgreSqlJobScheduler>(),
                services.GetRequiredService<TimeProvider>()));
        builder.Services.AddScoped<IDocumentMaintenanceHistoryQuery>(services => services.GetRequiredService<DocumentMaintenanceHistoryQuery>());
        builder.Services.AddScoped<IDocumentMaintenanceTimelineQuery>(services => services.GetRequiredService<DocumentMaintenanceHistoryQuery>());
        builder.Services.AddScoped<IDocumentMaintenanceExecutionsQuery>(services => services.GetRequiredService<DocumentMaintenanceHistoryQuery>());
        builder.AddKeyedNpgsqlDataSource(ResourceNames.AdminDatabase,
            configureDataSourceBuilder: dataSourceBuilder => ConfigureNpgsqlDataSource(dataSourceBuilder, AdminDataSourceName));
        builder.Services.AddSingleton(services => new PostgreSqlJobScheduler(
            services.GetRequiredKeyedService<NpgsqlDataSource>(ResourceNames.AdminDatabase),
            DocumentMaintenanceSchedule.DurableSchema));
        builder.Services.AddScoped<IDocumentMaintenanceControlStore, DocumentMaintenanceControlStore>();
        builder.Services.AddScoped<IMessagingControlStore, MessagingControlStore>();

        return builder;
    }

    /// <summary>
    /// Adds Admin persistence services used by the dedicated database initialization application.
    /// </summary>
    /// <param name="builder">The application builder to configure.</param>
    /// <typeparam name="TApplicationBuilder">The type of the application builder, constrained to <see cref="IHostApplicationBuilder"/>.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TApplicationBuilder AddAdminDatabaseInitialization<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddAdminWriteDbContext();
        AddAdminTourIntegrationEventContracts(builder.Services);
        builder.Services.AddDomainEventProcessing();
        builder.Services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        builder.Services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddScoped(sp => new DevelopmentDataInitializer(
                sp.GetRequiredService<AdminWriteDbContext>(),
                sp.GetRequiredService<TimeProvider>()));
        }

        return builder;
    }

    /// <summary>
    /// Adds the Admin-owned worker that claims Catalog-database transport rows for consumer <c>admin</c>
    /// and applies Branding revisions and Tour retirement completions in the Admin database.
    /// </summary>
    /// <remarks>
    /// While the projection is recovering, a fenced event is deferred without using an attempt, so it stays pending until
    /// the authorized reseed instead of being poisoned by the fence itself. Any other failure uses an attempt and is
    /// poisoned at <see cref="IntegrationEventConsumerLimits.MaxConsumeAttempts" />, like the Catalog consumers. Old-epoch
    /// events are quarantined in the inbox.
    /// </remarks>
    /// <param name="builder">The application builder to configure.</param>
    /// <typeparam name="TApplicationBuilder">The application builder type.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TApplicationBuilder AddAdminIntegrationEventWorkerInfrastructure<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddAdminWriteDbContext();
        AddAdminTourIntegrationEventContracts(builder.Services);
        builder.Services.AddDomainEventProcessing();
        builder.Services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        builder.Services.AddIntegrationEventTransportStorage<AdminWriteDbContext>();
        builder.Services.AddScoped<IBrandingProjectionStore, EfBrandingProjectionStore>();
        builder.Services.AddScoped<ITourRetirementCompletion, TourRetirementCompletion>();
        builder.Services.AddAdminBrandingProjection();

        builder.AddNpgsqlDbContext<AdminBrandingTransportDbContext>(
            ResourceNames.CatalogDatabase,
            configureDbContextOptions: options =>
            {
                ConfigureNpgsqlTracing(options, BrandingTransportDataSourceName);
                builder.Services.ApplyDbContextOptionConfigurations<AdminBrandingTransportDbContext>(
                    options,
                    builder.Environment.IsDevelopment());
            });
        builder.Services.AddPostgreSqlIntegrationEventTransportConsumer<AdminBrandingTransportDbContext>(
            IntegrationEventConsumerNames.Admin,
            static options =>
            {
                options.MaxConsumeAttempts = IntegrationEventConsumerLimits.MaxConsumeAttempts;
                options.DeferConsumeWhen = static exception => exception is BrandingProjectionRecoveringException;
            });

        return builder;
    }

    /// <summary>Registers the runtime wire contracts used by generated Admin Tour event dispatch.</summary>
    internal static void AddAdminTourIntegrationEventContracts(IServiceCollection services)
    {
        services.AddIntegrationEventContract(
            AdminTourCreatedIntegrationEvent.EventType,
            AdminIntegrationEventJsonContext.Default.AdminTourCreatedIntegrationEvent);
        services.AddIntegrationEventContract(
            AdminTourRetiredIntegrationEvent.EventType,
            AdminIntegrationEventJsonContext.Default.AdminTourRetiredIntegrationEvent);
    }

    private static TApplicationBuilder AddAdminRuntimeBackgroundServices<TApplicationBuilder>(
        this TApplicationBuilder builder,
        bool addRuntimeBackgroundServices)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        if (addRuntimeBackgroundServices)
        {
            builder.Services.AddScoped<DocumentMaintenanceDrain>();
            builder.Services.AddHostedService<DurableDocumentMaintenanceHostedService>();
            builder.Services.AddIntegrationEventOutboxRelay<AdminWriteDbContext>(
                static options => options.StorePublishExceptionTypeOnly = true);
            builder.Services.AddPostgreSqlIntegrationEventOutboxRelayAtomicClaims<AdminWriteDbContext>();
        }

        return builder;
    }

    private static void AddAdminWriteDbContext<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        builder.Services.TryAddSingleton<IAuditTrailSink<DocumentAuditRecord>, DocumentAuditTrailSink>();
        builder.Services.TryAddSingleton<IAuditTrailSink<TourRetirementAuditRecord>, TourRetirementAuditTrailSink>();
        builder.Services.TryAddSingleton<IAuditTrailSink<StaffDirectoryAuditRecord>, StaffDirectoryAuditTrailSink>();
        builder.Services.TryAddSingleton<IAuditTrailSink<SubjectRequestAuditRecord>, SubjectRequestAuditTrailSink>();
        builder.Services.AddDomainEventDispatch<AdminWriteDbContext>();
        builder.Services.AddIdempotencyStore<AdminWriteDbContext>();
        builder.Services.AddAdminDispositionHolds();

        builder.AddNpgsqlDbContext<AdminWriteDbContext>(
            ResourceNames.AdminDatabase,
            configureDbContextOptions: options => ConfigureAdminWriteDbContext(builder, options));
    }

    private static void AddAdminReadDbContext<TApplicationBuilder>(this TApplicationBuilder builder)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        builder.Services.AddIntegrationEventTransportStorage<AdminReadDbContext>();
        builder.Services.AddIntegrationEventOutboxStorage<AdminReadDbContext>();
        builder.Services.ConfigureIntegrationEventStorage<AdminReadDbContext>(options =>
        {
            options.ExcludeOutboxFromMigrations = true;
            options.ExcludeTransportFromMigrations = true;
        });
        builder.AddNpgsqlDbContext<AdminReadDbContext>(
            ResourceNames.AdminDatabase,
            configureDbContextOptions: options => ConfigureReadDatabaseOptions(builder, options));
    }

    private static void ConfigureReadDatabaseOptions<TApplicationBuilder>(
        TApplicationBuilder builder,
        DbContextOptionsBuilder options)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        ConfigureNpgsqlTracing(options, AdminDataSourceName);
        options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        builder.Services.ApplyDbContextOptionConfigurations<AdminReadDbContext>(options, builder.Environment.IsDevelopment());
    }

    private static void ConfigureAdminWriteDbContext<TApplicationBuilder>(
        TApplicationBuilder builder,
        DbContextOptionsBuilder options)
        where TApplicationBuilder : IHostApplicationBuilder
    {
        ConfigureNpgsqlTracing(options, AdminDataSourceName);
        builder.Services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, builder.Environment.IsDevelopment());
    }

    private static void ConfigureNpgsqlTracing(DbContextOptionsBuilder options, string dataSourceName)
    {
        options.UseNpgsql(providerOptions => providerOptions.ConfigureDataSource(
            dataSourceBuilder => ConfigureNpgsqlDataSource(dataSourceBuilder, dataSourceName)));
    }

    private static void ConfigureNpgsqlDataSource(NpgsqlDataSourceBuilder dataSourceBuilder, string dataSourceName)
    {
        dataSourceBuilder.Name = dataSourceName;
        dataSourceBuilder.ConfigureTracingWithoutFirstResponseEvent();
    }

}
