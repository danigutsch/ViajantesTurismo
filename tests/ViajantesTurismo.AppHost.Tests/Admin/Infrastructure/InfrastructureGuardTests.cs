using System.Text.Json;
using Npgsql;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Operations;
using ViajantesTurismo.Admin.Infrastructure.Payments;
using ViajantesTurismo.Admin.Infrastructure.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class InfrastructureGuardTests
{
    private const string Actor = "staff-subject-7f3a";
    private const string Reason = "private operator reason";

    [Theory]
    [InlineData(DocumentMaintenanceJob.Drafts, "admin-document-draft-retention")]
    [InlineData(DocumentMaintenanceJob.Audit, "admin-document-audit-retention")]
    [InlineData(DocumentMaintenanceJob.Idempotency, "admin-document-idempotency-retention")]
    public void Each_maintenance_job_resolves_to_its_stable_scheduler_name(DocumentMaintenanceJob job, string expected)
    {
        // Act
        var name = DocumentMaintenanceSchedule.GetJobName(job);

        // Assert
        name.ShouldBe(expected);
    }

    [Fact]
    public void A_maintenance_job_outside_the_allowlist_has_no_scheduler_name()
    {
        // Act
        var resolve = () => DocumentMaintenanceSchedule.GetJobName((DocumentMaintenanceJob)999);

        // Assert
        resolve.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_maintenance_control_audit_prints_neither_its_actor_nor_its_reason()
    {
        // Arrange
        var audit = new DocumentMaintenanceControlAudit(
            Guid.CreateVersion7(), DocumentMaintenanceJob.Audit, DocumentMaintenanceControlAction.Pause, null, Actor, Reason, DateTimeOffset.UnixEpoch);

        // Act
        var text = audit.ToString();

        // Assert
        text.ShouldBe("DocumentMaintenanceControlAudit [redacted]");
        text.ShouldNotContain(Actor, StringComparison.Ordinal);
        text.ShouldNotContain(Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_messaging_control_audit_prints_neither_its_actor_nor_its_reason()
    {
        // Arrange
        var audit = new MessagingControlAudit(
            Guid.CreateVersion7(), MessagingControlAction.ExportDiagnostics, "event-1", Actor, Reason, DateTimeOffset.UnixEpoch);

        // Act
        var text = audit.ToString();

        // Assert
        text.ShouldBe("MessagingControlAudit [redacted]");
        text.ShouldNotContain(Actor, StringComparison.Ordinal);
        text.ShouldNotContain(Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_payment_instruction_snapshot_state_prints_none_of_its_protected_values()
    {
        // Arrange
        var state = new PaymentInstructionSnapshotState(1, Guid.CreateVersion7(), 1, null!, null!, Actor, DateTimeOffset.UnixEpoch);

        // Act
        var text = state.ToString();

        // Assert
        text.ShouldBe("PaymentInstructionSnapshotState [redacted]");
        text.ShouldNotContain(Actor, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, DocumentDraftSchema.ActiveFinalizedLineageConstraint, true)]
    [InlineData(PostgresErrorCodes.UniqueViolation, DocumentDraftSchema.RevisionUniqueIndex, false)]
    [InlineData(PostgresErrorCodes.CheckViolation, DocumentDraftSchema.ActiveFinalizedLineageConstraint, false)]
    public void Only_a_unique_violation_of_the_active_finalized_constraint_is_a_finalized_lineage_conflict(
        string sqlState, string constraint, bool expected)
    {
        // Arrange
        var exception = new PostgresException("violation", "ERROR", "ERROR", sqlState, constraintName: constraint);

        // Act
        var conflict = DocumentDraftSchema.IsActiveFinalizedLineageConflict(exception);

        // Assert
        conflict.ShouldBe(expected);
    }

    [Theory]
    [InlineData("978")]
    [InlineData("\"\"")]
    public void A_stored_currency_that_is_not_a_code_string_is_refused(string json)
    {
        // Act
        var read = () => JsonSerializer.Deserialize(json, PaymentPersistenceJsonContext.Default.Options.GetTypeInfo<Currency>());

        // Assert
        read.ShouldThrow<JsonException>();
    }

    [Fact]
    public void A_stored_currency_code_round_trips_as_a_plain_string()
    {
        // Arrange
        var typeInfo = PaymentPersistenceJsonContext.Default.Options.GetTypeInfo<Currency>();

        // Act
        var json = JsonSerializer.Serialize(Currency.Brl, typeInfo);
        var restored = JsonSerializer.Deserialize(json, typeInfo);

        // Assert
        json.ShouldBe("\"BRL\"");
        restored.ShouldBe(Currency.Brl);
    }

    [Fact]
    public async Task A_tour_retirement_audit_entry_is_refused_outside_an_admin_save()
    {
        // Arrange
        var sink = new TourRetirementAuditTrailSink();
        var entry = new TourRetirementAuditRecord(Guid.CreateVersion7(), Guid.CreateVersion7(), Actor, DateTime.UnixEpoch, ResultStatus.Ok);

        // Act
        Func<Task> append = () => sink.Append(entry, TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await append.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public async Task A_subject_request_audit_entry_is_refused_outside_an_admin_save()
    {
        // Arrange
        var sink = new SubjectRequestAuditTrailSink();
        var entry = new SubjectRequestAuditRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), SubjectRequestAction.Opened, SubjectRequestStatus.AwaitingVerification, Actor, null, null, null, null, null,
            DateTime.UnixEpoch);

        // Act
        Func<Task> append = () => sink.Append(entry, TestContext.Current.CancellationToken).AsTask();

        // Assert
        _ = await append.ShouldThrow<InvalidOperationException>();
    }
}
