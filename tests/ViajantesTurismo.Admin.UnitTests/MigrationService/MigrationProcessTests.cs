using Microsoft.Extensions.Options;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.UnitTests.Infrastructure;
using ViajantesTurismo.MigrationService;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Testing.Hosting;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MigrationProcessTests
{
    [Fact]
    public void The_default_entry_point_registers_health_checks_and_database_initialization()
    {
        // Arrange
        var assembly = typeof(MigrationProcess).Assembly;
        string[] args =
        [
            "--environment=Production",
            $"--ConnectionStrings:{ResourceNames.AdminDatabase}=Host=localhost;Database=admin;Username=test;Password=test",
            $"--ConnectionStrings:{ResourceNames.CatalogDatabase}=Host=localhost;Database=catalog;Username=test;Password=test",
            $"--ConnectionStrings:{ResourceNames.SecurityDatabase}=Host=localhost;Database=security;Username=test;Password=test"
        ];

        // Act
        using var host = EntryPointHost.Build(assembly, args);

        // Assert
        host.HasHealthCheck("self", "live").ShouldBeTrue();
        host.Registers<DatabaseInitializationWorker>().ShouldBeTrue();
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public async Task The_entry_point_passes_startup_validation_outside_development_as_the_governed_verifier(string environmentName)
    {
        // Arrange
        using var entryPoint = MigrationEntryPoint.Build(environmentName);

        // Act
        var failure = await Record.ExceptionAsync(() => entryPoint.ValidateStartup(TestContext.Current.CancellationToken));

        // Assert
        failure.ShouldBeNull();
        entryPoint.Owner.ShouldBe(SchemaChangeOwner.GovernedExecutor);
    }

    [Fact]
    public async Task The_entry_point_fails_startup_validation_only_for_its_own_setting()
    {
        // Arrange
        using var entryPoint = MigrationEntryPoint.Build("Production", "--SchemaChanges:Owner=7");

        // Act
        var failure = await Record.ExceptionAsync(() => entryPoint.ValidateStartup(TestContext.Current.CancellationToken));

        // Assert
        failure.ShouldBeOfType<OptionsValidationException>().Message.ShouldBe(
            "SchemaChanges:Owner must be GovernedExecutor or RuntimeMigrations.");
    }

    [Fact]
    public async Task Returns_zero_after_successful_run_and_cleanup()
    {
        // Arrange
        using var host = new MigrationProcessTestHost(_ => Task.CompletedTask);

        // Act
        var exitCode = await MigrationProcess.Run(() => host);

        // Assert
        exitCode.ShouldBe(0);
        host.StartCalled.ShouldBeTrue();
        host.InitializationCalled.ShouldBeTrue();
        host.InitializationToken.ShouldBe(host.ApplicationStopping);
        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
        host.LifecycleEvents.ShouldBe(["Start", "Initialize", "Stop", "Dispose"]);
        host.StartToken.IsCancellationRequested.ShouldBeFalse();
        host.StopToken.ShouldBe(CancellationToken.None);
    }

    [Fact]
    public async Task Returns_one_and_cleans_up_after_initialization_failure()
    {
        // Arrange
        var failure = new InvalidOperationException("boom");
        using var host = new MigrationProcessTestHost(_ => throw failure);
        Exception? reportedFailure = null;

        // Act
        var exitCode = await MigrationProcess.Run(() => host, exception => reportedFailure = exception);

        // Assert
        exitCode.ShouldBe(1);
        reportedFailure.ShouldBeSameAs(failure);
        host.StartCalled.ShouldBeTrue();
        host.InitializationCalled.ShouldBeTrue();
        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
        host.LifecycleEvents.ShouldBe(["Start", "Initialize", "Stop", "Dispose"]);
        host.StopToken.ShouldBe(CancellationToken.None);
    }

    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public void Formats_failure_as_exception_type_without_sensitive_content()
    {
        // Arrange
        const string sensitiveMessage = "traveler@example.com at /customers/private";
        var failure = new InvalidOperationException(sensitiveMessage);

        // Act
        var formattedFailure = MigrationProcess.FormatFailure(failure);

        // Assert
        formattedFailure.ShouldBe("System.InvalidOperationException");
    }

    [Fact]
    public async Task Returns_one_and_cleans_up_after_cancellation()
    {
        // Arrange
        using var host = new MigrationProcessTestHost(
            ct =>
            {
                ct.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
            cancelDuringInitialization: true);

        // Act
        var exitCode = await MigrationProcess.Run(() => host);

        // Assert
        exitCode.ShouldBe(1);
        host.InitializationToken.IsCancellationRequested.ShouldBeTrue();
        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
    }

    [Fact]
    public async Task Returns_one_and_disposes_after_startup_failure()
    {
        // Arrange
        using var host = new MigrationProcessTestHost(
            _ => Task.CompletedTask,
            startFailure: new InvalidOperationException("start failed"));

        // Act
        var exitCode = await MigrationProcess.Run(() => host);

        // Assert
        exitCode.ShouldBe(1);
        host.StartCalled.ShouldBeTrue();
        host.InitializationCalled.ShouldBeFalse();
        host.StopCalled.ShouldBeFalse();
        host.DisposeCalled.ShouldBeTrue();
    }

    [Fact]
    public async Task Returns_one_and_disposes_after_shutdown_failure()
    {
        // Arrange
        using var host = new MigrationProcessTestHost(
            _ => Task.CompletedTask,
            stopFailure: new InvalidOperationException("stop failed"));

        // Act
        var exitCode = await MigrationProcess.Run(() => host);

        // Assert
        exitCode.ShouldBe(1);
        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
    }

    [Fact]
    public async Task Returns_one_after_disposal_failure()
    {
        // Arrange
        using var host = new MigrationProcessTestHost(
            _ => Task.CompletedTask,
            disposeFailure: new InvalidOperationException("dispose failed"));

        // Act
        var exitCode = await MigrationProcess.Run(() => host);

        // Assert
        exitCode.ShouldBe(1);
        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
    }

    [Fact]
    public async Task Reports_initialization_and_cleanup_failures_without_masking_the_primary_failure()
    {
        // Arrange
        var initializationFailure = new InvalidOperationException("initialization failed");
        var stopFailure = new InvalidOperationException("stop failed");
        var disposeFailure = new InvalidOperationException("dispose failed");
        using var host = new MigrationProcessTestHost(
            _ => throw initializationFailure,
            stopFailure: stopFailure,
            disposeFailure: disposeFailure);
        Exception? reportedFailure = null;

        // Act
        var exitCode = await MigrationProcess.Run(() => host, exception => reportedFailure = exception);

        // Assert
        exitCode.ShouldBe(1);
        var aggregateFailure = reportedFailure.ShouldBeOfType<AggregateException>();
        aggregateFailure.InnerExceptions.ShouldBe([initializationFailure, stopFailure, disposeFailure]);
        host.LifecycleEvents.ShouldBe(["Start", "Initialize", "Stop", "Dispose"]);
    }
}
