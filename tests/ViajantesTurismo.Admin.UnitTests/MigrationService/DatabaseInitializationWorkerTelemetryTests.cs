using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.UnitTests.Infrastructure;
using ViajantesTurismo.MigrationService;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class DatabaseInitializationWorkerTelemetryTests
{
    [Fact]
    public void Does_not_capture_an_unrelated_activity_source_with_the_same_name()
    {
        // Arrange
        List<Activity> stoppedActivities = [];
        using var harness = DatabaseInitializationWorkerHarness.Create(static _ => Task.CompletedTask);
        using var listener = DatabaseInitializationWorkerTestHelpers.CreateCapturingListener(harness.ActivitySource, stoppedActivities);
        using var unrelatedSource = new ActivitySource(DatabaseInitializationWorker.ActivitySourceName);

        // Act
        unrelatedSource.StartActivity("Unrelated")?.Dispose();

        // Assert
        stoppedActivities.ShouldBeEmpty();
    }

    [Fact]
    public async Task Records_a_successful_initialization_span_without_an_exception_event()
    {
        // Arrange
        List<Activity> stoppedActivities = [];
        var initializationCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.Create(_ =>
        {
            initializationCalled = true;
            return Task.CompletedTask;
        });
        using var listener = DatabaseInitializationWorkerTestHelpers.CreateCapturingListener(harness.ActivitySource, stoppedActivities);
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        var activity = stoppedActivities.ShouldHaveSingleItem();
        activity.OperationName.ShouldBe("DatabaseInitialization");
        activity.Source.Name.ShouldBe(DatabaseInitializationWorker.ActivitySourceName);
        activity.Status.ShouldBe(ActivityStatusCode.Ok);
        activity.StatusDescription.ShouldBeNull();
        activity.Tags.ShouldContain(static tag => tag.Key == "operation.type" && tag.Value == "database_initialization");
        activity.Tags.ShouldContain(static tag => tag.Key == "worker.type" && tag.Value == "migration");
        activity.Events.ShouldNotContain(static activityEvent => activityEvent.Name == "exception");
        initializationCalled.ShouldBeTrue();
        durations.ShouldRecordInitializationDuration("success");
    }

    [Fact]
    public async Task Records_a_failed_initialization_span_without_exception_content()
    {
        // Arrange
        List<Activity> stoppedActivities = [];
        var initializationCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.Create(_ =>
        {
            initializationCalled = true;
            throw new InvalidOperationException("boom");
        });
        using var listener = DatabaseInitializationWorkerTestHelpers.CreateCapturingListener(harness.ActivitySource, stoppedActivities);
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker();

        // Act
        var exception = await ShouldAssertionExtensions.ShouldThrow<InvalidOperationException>(() => DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None));

        // Assert
        exception.Message.ShouldBe("boom");
        var activity = stoppedActivities.ShouldHaveSingleItem();
        activity.OperationName.ShouldBe("DatabaseInitialization");
        activity.Source.Name.ShouldBe(DatabaseInitializationWorker.ActivitySourceName);
        activity.Status.ShouldBe(ActivityStatusCode.Error);
        activity.StatusDescription.ShouldBeNull();
        activity.Tags.ShouldContain(static tag => tag.Key == "operation.type" && tag.Value == "database_initialization");
        activity.Tags.ShouldContain(static tag => tag.Key == "worker.type" && tag.Value == "migration");
        activity.Tags.ShouldContain(static tag => tag.Key == "error.type" && tag.Value == nameof(InvalidOperationException));
        activity.Tags.ShouldNotContain(static tag => tag.Key.StartsWith("exception.", StringComparison.Ordinal));
        activity.Events.ShouldNotContain(static activityEvent => activityEvent.Name == "exception");
        initializationCalled.ShouldBeTrue();
        durations.ShouldRecordInitializationDuration("error");
    }

    [Fact]
    public async Task Does_not_record_an_error_for_a_cancelled_initialization_span()
    {
        // Arrange
        List<Activity> stoppedActivities = [];
        var initializationCalled = false;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var harness = DatabaseInitializationWorkerHarness.Create(ct =>
        {
            initializationCalled = true;
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });
        using var listener = DatabaseInitializationWorkerTestHelpers.CreateCapturingListener(harness.ActivitySource, stoppedActivities);
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker();

        // Act
        await ShouldAssertionExtensions.ShouldThrow<OperationCanceledException>(() => DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, cancellation.Token));

        // Assert
        var activity = stoppedActivities.ShouldHaveSingleItem();
        activity.OperationName.ShouldBe("DatabaseInitialization");
        activity.Source.Name.ShouldBe(DatabaseInitializationWorker.ActivitySourceName);
        activity.Status.ShouldBe(ActivityStatusCode.Unset);
        activity.StatusDescription.ShouldBeNull();
        activity.Tags.ShouldContain(static tag => tag.Key == "operation.type" && tag.Value == "database_initialization");
        activity.Tags.ShouldContain(static tag => tag.Key == "worker.type" && tag.Value == "migration");
        activity.Events.ShouldNotContain(static activityEvent => activityEvent.Name == "exception");
        initializationCalled.ShouldBeTrue();
        durations.ShouldRecordInitializationDuration("cancelled");
    }

    [Fact]
    public async Task Records_an_unsignaled_cancellation_as_a_failure()
    {
        // Arrange
        List<Activity> stoppedActivities = [];
        using var harness = DatabaseInitializationWorkerHarness.Create(_ => throw new OperationCanceledException("unexpected"));
        using var listener = DatabaseInitializationWorkerTestHelpers.CreateCapturingListener(harness.ActivitySource, stoppedActivities);
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker();

        // Act
        _ = await ShouldAssertionExtensions.ShouldThrow<OperationCanceledException>(() => DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None));

        // Assert
        var activity = stoppedActivities.ShouldHaveSingleItem();
        activity.Status.ShouldBe(ActivityStatusCode.Error);
        activity.StatusDescription.ShouldBeNull();
        activity.Tags.ShouldContain(static tag =>
            tag.Key == "error.type" && tag.Value == nameof(OperationCanceledException));
        activity.Events.ShouldNotContain(static activityEvent => activityEvent.Name == "exception");
        durations.ShouldRecordInitializationDuration("error");
    }

    [Fact]
    public async Task Default_worker_runs_development_data_initialization()
    {
        // Arrange
        using var harness = DatabaseInitializationWorkerHarness.CreateWithDefaultInitialization(Environments.Development);
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateDefaultWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        await harness.ShouldContainDevelopmentData(TestContext.Current.CancellationToken);
        var probe = harness.StoreProbe.ShouldNotBeNull();
        probe.CatalogResolved.ShouldBeTrue();
        probe.BrandingResolved.ShouldBeTrue();
        probe.ManagementSecurityResolved.ShouldBeTrue();
        durations.ShouldRecordInitializationDuration("success");
    }

    [Fact]
    public async Task Default_worker_in_production_skips_development_data()
    {
        // Arrange
        using var harness = DatabaseInitializationWorkerHarness.CreateWithDefaultInitialization(Environments.Production);
        var worker = harness.CreateDefaultWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        await harness.ShouldNotContainDevelopmentData(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_worker_that_owns_schema_changes_outside_development_runs_migrations_without_development_data()
    {
        // Arrange
        var migrationsCalled = false;
        var developmentDataCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.Create(
            Environments.Production,
            _ =>
            {
                migrationsCalled = true;
                return Task.CompletedTask;
            },
            _ =>
            {
                developmentDataCalled = true;
                return Task.CompletedTask;
            });
        var worker = harness.CreateWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        migrationsCalled.ShouldBeTrue();
        developmentDataCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task A_development_worker_that_owns_schema_changes_runs_migrations_and_development_data()
    {
        // Arrange
        var migrationsCalled = false;
        var developmentDataCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.Create(
            Environments.Development,
            _ =>
            {
                migrationsCalled = true;
                return Task.CompletedTask;
            },
            _ =>
            {
                developmentDataCalled = true;
                return Task.CompletedTask;
            });
        var worker = harness.CreateWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        migrationsCalled.ShouldBeTrue();
        developmentDataCalled.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public async Task A_governed_worker_verifies_the_schema_state_without_running_migrations(
        string environmentName, bool seedsDevelopmentData)
    {
        // Arrange
        var migrationsCalled = false;
        var developmentDataCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.CreateGoverned(
            environmentName,
            [],
            _ =>
            {
                migrationsCalled = true;
                return Task.CompletedTask;
            },
            _ =>
            {
                developmentDataCalled = true;
                return Task.CompletedTask;
            });
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker();

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        migrationsCalled.ShouldBeFalse();
        developmentDataCalled.ShouldBe(seedsDevelopmentData);
        durations.ShouldRecordInitializationDuration("success");
    }

    [Fact]
    public async Task A_governed_worker_fails_closed_and_names_each_store_behind_the_expected_state()
    {
        // Arrange
        var migrationsCalled = false;
        var developmentDataCalled = false;
        using var harness = DatabaseInitializationWorkerHarness.CreateGoverned(
            Environments.Development,
            [new GovernedSchemaGap("AdminWriteDbContext", "2 migration(s) not recorded, first 20261101000000_Example"), new GovernedSchemaGap("CatalogEventStore", "missing table(s) events")],
            _ =>
            {
                migrationsCalled = true;
                return Task.CompletedTask;
            },
            _ =>
            {
                developmentDataCalled = true;
                return Task.CompletedTask;
            });
        using var loggerProvider = new RecordingLoggerProvider();
        List<(string? Unit, double Duration, KeyValuePair<string, object?>[] Tags)> durations = [];
        using var meterListener = DatabaseInitializationWorkerTestHelpers.CreateDurationListener(harness.MeterFactory, durations);
        var worker = harness.CreateWorker(loggerProvider.Logger);

        // Act
        _ = await ShouldAssertionExtensions.ShouldThrow<GovernedSchemaStateException>(() => DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None));

        // Assert
        migrationsCalled.ShouldBeFalse();
        developmentDataCalled.ShouldBeFalse();
        var gaps = loggerProvider.Records.Where(static record => record.EventId.Name == "SchemaNotAtGovernedState")
            .Select(static record => record.Message).ToArray();
        gaps.Length.ShouldBe(2);
        gaps[0].ShouldContain("AdminWriteDbContext is not at the schema state this release expects: 2 migration(s) not recorded", StringComparison.Ordinal);
        gaps[1].ShouldContain("CatalogEventStore is not at the schema state this release expects: missing table(s) events", StringComparison.Ordinal);
        durations.ShouldRecordInitializationDuration("error");
    }

    [Fact]
    public async Task A_worker_that_owns_schema_changes_outside_development_warns_about_the_choice()
    {
        // Arrange
        using var harness = DatabaseInitializationWorkerHarness.Create(static _ => Task.CompletedTask);
        using var loggerProvider = new RecordingLoggerProvider();
        var worker = harness.CreateWorker(loggerProvider.Logger);

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        var warning = loggerProvider.Records.Where(static record => record.EventId.Name == "RuntimeMigrationsOutsideDevelopment").ShouldHaveSingleItem();
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.Message.ShouldContain("Production", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Default_worker_in_production_checks_every_store_without_seeding_or_migrating()
    {
        // Arrange
        using var harness = DatabaseInitializationWorkerHarness.CreateWithDefaultInitialization(Environments.Production);
        using var loggerProvider = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(loggerProvider));
        var worker = harness.CreateDefaultWorker(loggerFactory);

        // Act
        await DatabaseInitializationWorkerTestHelpers.ExecuteWorker(worker, CancellationToken.None);

        // Assert
        var probe = harness.StoreProbe.ShouldNotBeNull();
        probe.CatalogResolved.ShouldBeTrue();
        probe.BrandingResolved.ShouldBeTrue();
        probe.ManagementSecurityResolved.ShouldBeTrue();
        loggerProvider.Records.ShouldContain(static record => record.EventId.Name == "GovernedVerificationStarted");
        loggerProvider.Records.ShouldNotContain(static record => record.EventId.Name == "RuntimeMigrationsOutsideDevelopment");
        await harness.ShouldNotContainDevelopmentData(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Uses_the_database_initialization_worker_logger_category()
    {
        // Arrange
        using var harness = DatabaseInitializationWorkerHarness.CreateWithDefaultInitialization(Environments.Development);
        using var loggerProvider = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(loggerProvider));

        // Act
        _ = harness.CreateDefaultWorker(loggerFactory);

        // Assert
        loggerProvider.CategoryNames.ShouldHaveSingleItem().ShouldBe(typeof(DatabaseInitializationWorker).FullName);
    }

}
