using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.Branding;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Npgsql;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Branding.Infrastructure;

/// <summary>
/// Provides extension methods for setting up Branding infrastructure services.
/// </summary>
public static class BrandingInfrastructureDependencyInjection
{
    private const string DataSourceName = "branding";
    private const string MigrationsHistoryTable = "__EFMigrationsHistory_Branding";

    /// <summary>
    /// Adds Branding infrastructure services to the application builder.
    /// </summary>
    /// <param name="builder">The application builder to configure.</param>
    /// <typeparam name="TBuilder">The application builder type.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TBuilder AddBrandingInfrastructure<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        return builder.AddBrandingInfrastructure(addOutboxRelay: true);
    }

    /// <summary>
    /// Adds Branding infrastructure services with an explicit outbox-relay registration choice.
    /// </summary>
    /// <param name="builder">The application builder to configure.</param>
    /// <param name="addOutboxRelay">Whether to register the runtime outbox relay.</param>
    /// <typeparam name="TBuilder">The application builder type.</typeparam>
    /// <returns>The updated application builder.</returns>
    public static TBuilder AddBrandingInfrastructure<TBuilder>(
        this TBuilder builder,
        bool addOutboxRelay)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddNpgsqlDbContext<BrandingDbContext>(
            ResourceNames.CatalogDatabase,
            configureDbContextOptions: options => ConfigureBrandingDatabaseOptions<BrandingDbContext, TBuilder>(builder, options));

        AddBrandingStore(builder.Services);
        if (addOutboxRelay)
        {
            builder.Services.AddIntegrationEventOutboxRelay<BrandingDbContext>(
                static options => options.StorePublishExceptionTypeOnly = true);
            builder.Services.AddPostgreSqlIntegrationEventOutboxRelayAtomicClaims<BrandingDbContext>();
            builder.Services.AddHostedService<BrandingLogoReclamationHostedService>();
        }

        return builder;
    }

    /// <summary>
    /// Registers the Branding store with every service that contributes to the <see cref="BrandingDbContext"/> model.
    /// EF Core caches one model per context type, so the host and the deployment bootstrap must build the same one.
    /// </summary>
    private static void AddBrandingStore(IServiceCollection services)
    {
        services.AddScoped<EfBrandingSettingsStore>();
        services.AddScoped<IBrandingSettingsStore>(provider => provider.GetRequiredService<EfBrandingSettingsStore>());
        services.AddScoped<IBrandingSettingsRevisionStore>(provider => provider.GetRequiredService<EfBrandingSettingsStore>());
        services.AddScoped<IBrandingSourceRecovery>(provider => provider.GetRequiredService<EfBrandingSettingsStore>());
        services.AddKeyedSingleton<IIntegrationEventSerializer, BrandingIntegrationEventSerializer>(typeof(BrandingDbContext));
        services.ConfigureIntegrationEventStorage<BrandingDbContext>(ConfigureBrandingIntegrationEventStorage);
        services.AddIntegrationEventOutbox<BrandingDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<BrandingDbContext>(IntegrationEventConsumerNames.Admin);
    }

    /// <summary>Starts the default Branding settings at revision 1 after migrations when no settings row exists.</summary>
    /// <param name="services">A scoped service provider with Branding infrastructure registered.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when revisions have started.</returns>
    public static async Task BootstrapBrandingRevisions(this IServiceProvider services, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(services);

        await services.GetRequiredService<EfBrandingSettingsStore>().Bootstrap(ct).ConfigureAwait(false);
    }

    /// <summary>Bootstraps the initial Branding revision in the deployment data transaction.</summary>
    /// <param name="transaction">The caller-owned, scoped PostgreSQL data transaction.</param>
    /// <param name="commandTimeoutSeconds">The reviewed command wait for the data step.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Whether the initial revision and outbox message were written.</returns>
    public static async Task<bool> BootstrapBrandingRevisions(
        NpgsqlTransaction transaction, int commandTimeoutSeconds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var connection = transaction.Connection ?? throw new InvalidOperationException("Branding bootstrap requires an active data transaction.");

        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        // The governed runner owns connection, transaction, and retry boundaries.
        services.AddDbContext<BrandingDbContext>(options =>
            options.UseNpgsql(connection, postgres => postgres.CommandTimeout(commandTimeoutSeconds)));
        AddBrandingStore(services);

        var provider = services.BuildServiceProvider();
        await using var providerLifetime = provider.ConfigureAwait(false);
        var scope = provider.CreateAsyncScope();
        await using var scopeLifetime = scope.ConfigureAwait(false);
        var context = scope.ServiceProvider.GetRequiredService<BrandingDbContext>();
        var enlisted = await context.Database.UseTransactionAsync(transaction, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Branding bootstrap could not use the data transaction.");
        await using var _ = enlisted.ConfigureAwait(false);
        return await scope.ServiceProvider.GetRequiredService<EfBrandingSettingsStore>().Bootstrap(ct).ConfigureAwait(false);
    }

    /// <summary>Configures integration event outbox and transport schemas for Branding.</summary>
    internal static void ConfigureBrandingIntegrationEventStorage(IntegrationEventStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Schema = DatabaseSchemas.Messaging;
        options.OutboxSchema = BrandingDbContext.SchemaName;
        options.TransportSchema = DatabaseSchemas.Messaging;
        options.ExcludeTransportFromMigrations = true;
    }

    private static void ConfigureBrandingDatabaseOptions<TContext, TBuilder>(
        TBuilder builder,
        DbContextOptionsBuilder options)
        where TContext : DbContext
        where TBuilder : IHostApplicationBuilder
    {
        options.UseNpgsql(providerOptions =>
        {
            providerOptions.MigrationsHistoryTable(
                MigrationsHistoryTable,
                schema: BrandingDbContext.MigrationsHistorySchemaName);
            providerOptions.ConfigureDataSource(ConfigureNpgsqlDataSource);
        });

        builder.Services.ApplyDbContextOptionConfigurations<TContext>(options, builder.Environment.IsDevelopment());
    }

    private static void ConfigureNpgsqlDataSource(NpgsqlDataSourceBuilder dataSourceBuilder)
    {
        dataSourceBuilder.Name = DataSourceName;
        dataSourceBuilder.ConfigureTracingWithoutFirstResponseEvent();
    }
}
