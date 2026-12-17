using System.Collections.Concurrent;
using System.Diagnostics;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Collection(CatalogTelemetryGroup.Name)]
public sealed class CatalogTelemetryTests
{
    [Fact]
    public async Task Tour_stream_unexpected_operation_cancelled_exception_emits_error_span_and_metric()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        var measurements = new ConcurrentQueue<string>();
        using var activityListener = CatalogTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var meterListener = CatalogTelemetryTestsHelpers.CreateMeterListener(measurements);
        using var rootActivity = CatalogTelemetryTestsHelpers.StartRootActivity();
        var handler = new AdminTourCreatedIntegrationHandler(new UnexpectedCancelledEventStore());
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "andes-2026",
            "Andes 2026");

        // Act
        var action = async () =>
            await handler.Handle(integrationEvent, TestContext.Current.CancellationToken);
        var exception = await action.ShouldThrow<OperationCanceledException>();

        // Assert
        var streamActivity = CatalogTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, CatalogTelemetry.ActivityTourStreamUpdate);
        streamActivity.Status.ShouldBe(ActivityStatusCode.Error);
        streamActivity.StatusDescription.ShouldBeNull();
        CatalogTelemetryTestsHelpers.HasTag(streamActivity, CatalogTelemetry.TagOutcome, CatalogTelemetry.OutcomeError).ShouldBeTrue();
        CatalogTelemetryTestsHelpers.HasTag(streamActivity, CatalogTelemetry.TagErrorType, exception.GetType().Name).ShouldBeTrue();
        streamActivity.Events.ShouldNotContain(activityEvent => string.Equals(activityEvent.Name, "exception", StringComparison.Ordinal));
        measurements.ShouldContain(CatalogTelemetry.MetricTourStreamUpdate, StringComparer.Ordinal);
        measurements.ShouldNotContain(IntegrationEventHandlingTelemetry.MetricIntegrationEvent, StringComparer.Ordinal);
    }

    [Fact]
    public async Task Tour_stream_cancellation_does_not_emit_error_telemetry()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        var measurements = new ConcurrentQueue<string>();
        using var activityListener = CatalogTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var meterListener = CatalogTelemetryTestsHelpers.CreateMeterListener(measurements);
        using var rootActivity = CatalogTelemetryTestsHelpers.StartRootActivity();
        var handler = new AdminTourCreatedIntegrationHandler(new CancelledEventStore());
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(),
            "andes-2026",
            "Andes 2026");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var action = async () =>
            await handler.Handle(integrationEvent, cancellation.Token);
        await action.ShouldThrow<OperationCanceledException>();

        // Assert
        var streamActivity = CatalogTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, CatalogTelemetry.ActivityTourStreamUpdate);
        streamActivity.Status.ShouldBe(ActivityStatusCode.Unset);
        streamActivity.Events.ShouldNotContain(static activityEvent => string.Equals(activityEvent.Name, "exception", StringComparison.Ordinal));
        measurements.ShouldNotContain(CatalogTelemetry.MetricTourStreamUpdate, StringComparer.Ordinal);
        measurements.ShouldNotContain(IntegrationEventHandlingTelemetry.MetricIntegrationEvent, StringComparer.Ordinal);
    }
}
