using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionExportRefusalTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = BackupPoint.AddHours(3);

    [Fact]
    public async Task Export_without_an_audit_context_is_refused_before_the_history_is_read()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var command = new ExportDocumentDispositionHistoryCommand(null, null!);

        // Act
        var result = await scenario.Send(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentAuditErrors.AuditContextRequired().ConvertError<DocumentDispositionHistoryExportDto>());
        command.TakeRejectionAudit().ShouldBeNull();
        scenario.Source.SnapshotReadCount.ShouldBe(0);
    }

    [Fact]
    public async Task Replay_without_an_audit_context_is_refused_before_the_restore_is_touched()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(Guid.CreateVersion7(), BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var command = new ReplayDocumentDispositionHistoryExportCommand(BackupPoint, file, null!);

        // Act
        var result = await scenario.Send(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(DocumentAuditErrors.AuditContextRequired().Status);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentAuditErrors.AuditContextRequired().ErrorDetails.ShouldNotBeNull().Detail);
        command.TakeRejectionAudit().ShouldBeNull();
        scenario.Restored.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Export_is_a_state_conflict_when_the_watermark_is_gone_by_the_time_the_snapshot_is_read()
    {
        // Arrange
        var source = new FakeDocumentDispositionHistoryStore();
        source.Add(DocumentDispositionTestData.Removal(Guid.CreateVersion7(), BackupPoint.AddMinutes(1)));
        source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var audits = new FakeDocumentAuditStore();
        var handler = new ExportDocumentDispositionHistoryCommandHandler(
            new WatermarklessSnapshotHistoryStore(source),
            new DocumentAuditWriter(audits, new FakeUnitOfWork(), new FakeTimeProvider(Now)),
            new DocumentDispositionHistorySigning(DocumentDispositionExportTestData.KeyRing),
            new FakeTimeProvider(Now));
        var command = new ExportDocumentDispositionHistoryCommand(null, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audits.Records.ShouldBeEmpty();
    }
}
