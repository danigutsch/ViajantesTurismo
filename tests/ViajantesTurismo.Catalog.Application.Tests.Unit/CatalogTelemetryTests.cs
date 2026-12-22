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
        using var telemetry = new CatalogTourStreamTelemetryCapture();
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
        var streamActivity = telemetry.TourStreamUpdateActivity();
        streamActivity.Status.ShouldBe(ActivityStatusCode.Error);
        streamActivity.StatusDescription.ShouldBeNull();
        CatalogTelemetryTestsHelpers.HasTag(streamActivity, CatalogTelemetry.TagOutcome, CatalogTelemetry.OutcomeError).ShouldBeTrue();
        CatalogTelemetryTestsHelpers.HasTag(streamActivity, CatalogTelemetry.TagErrorType, exception.GetType().Name).ShouldBeTrue();
        streamActivity.ShouldNotHaveRecordedAnExceptionEvent();
        telemetry.ShouldHaveMeasured(CatalogTelemetry.MetricTourStreamUpdate);
        telemetry.ShouldNotHaveMeasured(IntegrationEventHandlingTelemetry.MetricIntegrationEvent);
    }

    [Fact]
    public async Task Tour_stream_cancellation_does_not_emit_error_telemetry()
    {
        // Arrange
        using var telemetry = new CatalogTourStreamTelemetryCapture();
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
        var streamActivity = telemetry.TourStreamUpdateActivity();
        streamActivity.Status.ShouldBe(ActivityStatusCode.Unset);
        streamActivity.ShouldNotHaveRecordedAnExceptionEvent();
        telemetry.ShouldNotHaveMeasured(CatalogTelemetry.MetricTourStreamUpdate);
        telemetry.ShouldNotHaveMeasured(IntegrationEventHandlingTelemetry.MetricIntegrationEvent);
    }
}
