using System.Diagnostics;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class DocumentOperationTelemetryTests
{
    [Theory]
    [InlineData(DocumentOperation.Generate, "generate")]
    [InlineData(DocumentOperation.Preview, "preview")]
    [InlineData(DocumentOperation.Review, "review")]
    [InlineData(DocumentOperation.RequestChanges, "request_changes")]
    [InlineData(DocumentOperation.AcknowledgeChanges, "acknowledge_changes")]
    [InlineData(DocumentOperation.UpdateField, "update_field")]
    [InlineData(DocumentOperation.Approve, "approve")]
    [InlineData(DocumentOperation.Finalize, "finalize")]
    [InlineData(DocumentOperation.Regenerate, "regenerate")]
    [InlineData(DocumentOperation.WithdrawApproval, "withdraw_approval")]
    [InlineData(DocumentOperation.Void, "void")]
    [InlineData(DocumentOperation.Download, "download")]
    [InlineData(DocumentOperation.PurgeDrafts, "purge_drafts")]
    [InlineData(DocumentOperation.PurgeAudits, "purge_audits")]
    [InlineData(DocumentOperation.PurgeIdempotency, "purge_idempotency")]
    public async Task An_unclassified_operation_is_counted_and_traced_as_succeeded_under_its_stable_name(
        DocumentOperation operation, string expectedName)
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();
        var correlationId = Guid.CreateVersion7();

        // Act
        var result = await scenario.Telemetry.Record(
            operation, correlationId, () => ValueTask.FromResult(42), null, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(42);
        scenario.SingleMeasurement().ShouldBe((expectedName, "succeeded"));
        var activity = scenario.Activities.ShouldHaveSingleItem();
        activity.OperationName.ShouldBe("admin.document.operation");
        activity.GetTagItem("document.operation").ShouldBe(expectedName);
        activity.GetTagItem("document.outcome").ShouldBe("succeeded");
        activity.GetTagItem("document.correlation").ShouldBe(correlationId.ToString("N"));
        activity.Status.ShouldBe(ActivityStatusCode.Unset);
    }

    [Theory]
    [InlineData(DocumentOperationOutcome.Succeeded, "succeeded", ActivityStatusCode.Unset)]
    [InlineData(DocumentOperationOutcome.Rejected, "rejected", ActivityStatusCode.Unset)]
    [InlineData(DocumentOperationOutcome.Failed, "failed", ActivityStatusCode.Error)]
    [InlineData(DocumentOperationOutcome.Canceled, "canceled", ActivityStatusCode.Unset)]
    public async Task A_classified_operation_reports_the_classified_outcome_and_marks_only_failures_as_errors(
        DocumentOperationOutcome outcome, string expectedName, ActivityStatusCode expectedStatus)
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();

        // Act
        var result = await scenario.Telemetry.Record(
            DocumentOperation.Approve, Guid.CreateVersion7(), () => ValueTask.FromResult("response"), _ => outcome,
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe("response");
        scenario.SingleMeasurement().ShouldBe(("approve", expectedName));
        var activity = scenario.Activities.ShouldHaveSingleItem();
        activity.GetTagItem("document.outcome").ShouldBe(expectedName);
        activity.Status.ShouldBe(expectedStatus);
    }

    [Fact]
    public async Task A_caller_cancellation_is_rethrown_and_reported_as_canceled()
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        // Act
        Func<Task> record = () => scenario.Telemetry.Record(
            DocumentOperation.Download, Guid.CreateVersion7(),
            () => ValueTask.FromException<int>(new OperationCanceledException(cancellation.Token)), null, cancellation.Token).AsTask();

        // Assert
        _ = await record.ShouldThrow<OperationCanceledException>();
        scenario.SingleMeasurement().ShouldBe(("download", "canceled"));
        scenario.Activities.ShouldHaveSingleItem().Status.ShouldBe(ActivityStatusCode.Unset);
    }

    [Fact]
    public async Task A_cancellation_the_caller_did_not_request_is_rethrown_and_reported_as_failed()
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();

        // Act
        Func<Task> record = () => scenario.Telemetry.Record(
            DocumentOperation.Finalize, Guid.CreateVersion7(),
            () => ValueTask.FromException<int>(new OperationCanceledException("dependency timeout")), null,
            TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await record.ShouldThrow<OperationCanceledException>();
        scenario.SingleMeasurement().ShouldBe(("finalize", "failed"));
        scenario.Activities.ShouldHaveSingleItem().Status.ShouldBe(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task A_failed_operation_without_a_trace_listener_is_still_counted_as_failed()
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario(traced: false);

        // Act
        Func<Task> failing = () => scenario.Telemetry.Record(
            DocumentOperation.Void, Guid.CreateVersion7(),
            () => ValueTask.FromException<int>(new InvalidOperationException("store down")), null,
            TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await failing.ShouldThrow<InvalidOperationException>();
        scenario.SingleMeasurement().ShouldBe(("void", "failed"));
        scenario.Activities.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_operation_outside_the_allowlist_is_refused_before_it_runs()
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();
        var executed = false;

        // Act
        Func<Task> record = () => scenario.Telemetry.Record(
            (DocumentOperation)999, Guid.CreateVersion7(),
            () =>
            {
                executed = true;
                return ValueTask.FromResult(1);
            },
            null, TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await record.ShouldThrow<ArgumentOutOfRangeException>();
        executed.ShouldBeFalse();
        scenario.Metrics.Measurements.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_outcome_outside_the_allowlist_is_refused_instead_of_being_published()
    {
        // Arrange
        using var scenario = new DocumentOperationTelemetryScenario();

        // Act
        Func<Task> record = () => scenario.Telemetry.Record(
            DocumentOperation.Review, Guid.CreateVersion7(), () => ValueTask.FromResult(1),
            _ => (DocumentOperationOutcome)999, TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await record.ShouldThrow<ArgumentOutOfRangeException>();
        scenario.Metrics.Measurements.ShouldBeEmpty();
    }
}
