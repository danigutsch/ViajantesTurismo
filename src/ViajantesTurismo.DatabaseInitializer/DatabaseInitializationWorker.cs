using System.Diagnostics;
using System.Diagnostics.Metrics;
using SharedKernel.Branding.EntityFrameworkCore;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.DatabaseInitializer;

/// <summary>
/// Bootstraps the Branding revision on the migrated databases and seeds development data in Development.
/// </summary>
internal sealed class DatabaseInitializationWorker
{
    private const string ActivityOperationName = "DatabaseInitialization";
    private const string MeterName = "ViajantesTurismo.DatabaseInitializer";
    /// <summary>Name of the activity source that traces database initialization.</summary>
    public const string ActivitySourceName = "ViajantesTurismo.DatabaseInitializer.DatabaseInitializationWorker";
    private static readonly ActivitySource DefaultActivitySource = new(
        ActivitySourceName,
        typeof(DatabaseInitializationWorker).Assembly.GetName().Version?.ToString());
    private readonly ActivitySource activitySource;
    private readonly Func<IServiceProvider, CancellationToken, Task> developmentDataOperation;
    private readonly IHostEnvironment environment;
    private readonly ILogger logger;
    private readonly Meter meter;
    private readonly Func<IServiceProvider, CancellationToken, Task> bootstrapOperation;
    private readonly IServiceScopeFactory scopeFactory;

    /// <summary>Creates the worker with the default Branding bootstrap and development data operations.</summary>
    public DatabaseInitializationWorker(
        IServiceScopeFactory scopeFactory,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory,
        IMeterFactory meterFactory)
        : this(
            scopeFactory,
            environment,
            loggerFactory.CreateLogger<DatabaseInitializationWorker>(),
            meterFactory,
            static (services, ct) => services.BootstrapBrandingRevisions<BrandingDbContext>(ct),
            RunDevelopmentDataInitialization,
            DefaultActivitySource)
    {
    }

    /// <summary>Creates the worker with explicit operations and an optional activity source.</summary>
    internal DatabaseInitializationWorker(
        IServiceScopeFactory scopeFactory,
        IHostEnvironment environment,
        ILogger logger,
        IMeterFactory meterFactory,
        Func<IServiceProvider, CancellationToken, Task> bootstrapOperation,
        Func<IServiceProvider, CancellationToken, Task> developmentDataOperation,
        ActivitySource? activitySource = null)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(bootstrapOperation);
        ArgumentNullException.ThrowIfNull(developmentDataOperation);

        this.scopeFactory = scopeFactory;
        this.environment = environment;
        this.logger = logger;
        this.bootstrapOperation = bootstrapOperation;
        this.developmentDataOperation = developmentDataOperation;
        this.activitySource = activitySource ?? DefaultActivitySource;
        meter = meterFactory.Create(MeterName);
    }

    /// <summary>
    /// Runs the bootstrap operation and then the development data operation in Development, inside a traced scope.
    /// </summary>
    internal async Task Run(CancellationToken ct)
    {
        var duration = meter.CreateHistogram<double>(
            "database_initialization.duration",
            "s",
            "Duration of the Branding bootstrap and any development data initialization.");
        using var activity = activitySource.StartActivity(ActivityOperationName, ActivityKind.Producer, parentContext: default);
        var started = Stopwatch.GetTimestamp();
        var outcome = "error";

        try
        {
            activity?.SetTag("operation.type", "database_initialization");
            activity?.SetTag("worker.type", "database_initializer");
            logger.InitializationStarted();

            var scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                await bootstrapOperation(scope.ServiceProvider, ct);
                if (environment.IsDevelopment())
                {
                    await developmentDataOperation(scope.ServiceProvider, ct);
                }
            }

            activity?.SetStatus(ActivityStatusCode.Ok);
            logger.InitializationCompleted();
            outcome = "success";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = "cancelled";
            logger.InitializationCancelled();
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetTag("error.type", exception.GetType().Name);
            activity?.SetStatus(ActivityStatusCode.Error);

            logger.InitializationFailed(exception.GetType().Name);
            throw;
        }
        finally
        {
            duration.Record(
                Stopwatch.GetElapsedTime(started).TotalSeconds,
                new KeyValuePair<string, object?>("database_initialization.outcome", outcome));
        }
    }

    private static async Task RunDevelopmentDataInitialization(
        IServiceProvider serviceProvider,
        CancellationToken ct)
    {
        var initializer = serviceProvider.GetRequiredService<DevelopmentDataInitializer>();
        await initializer.Initialize(ct);
    }
}
