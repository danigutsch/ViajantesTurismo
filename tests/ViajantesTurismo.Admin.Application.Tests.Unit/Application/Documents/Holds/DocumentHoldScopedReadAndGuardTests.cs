using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHoldScopedReadAndGuardTests
{
    [Fact]
    public async Task Overview_of_an_unknown_document_is_not_found()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        _ = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));
        var query = DocumentHoldReadTestData.Query() with
        {
            DocumentId = Guid.CreateVersion7()
        };

        // Act
        var result = await harness.Overview.Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Overview_of_a_document_lists_only_its_lineage_and_reports_it_restrained_by_an_active_hold()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var own = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));
        _ = DocumentHoldReadTestData.AddHold(harness, Guid.CreateVersion7(), harness.Now.AddDays(30));
        var query = DocumentHoldReadTestData.Query() with
        {
            DocumentId = harness.DocumentId
        };

        // Act
        var result = await harness.Overview.Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.ShouldHaveSingleItem().Hold.Id.ShouldBe(own.Id);
        result.Value.IsLineageRestrained.ShouldBe(true);
    }

    [Fact]
    public async Task Overview_of_a_document_whose_only_hold_was_released_reports_it_unrestrained()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var released = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));
        released.Release(DocumentHoldHarness.SecondActorId, "reason.case-closed", harness.Now.AddMinutes(-1));
        _ = DocumentHoldReadTestData.AddHold(harness, Guid.CreateVersion7(), harness.Now.AddDays(30));
        var query = DocumentHoldReadTestData.Query() with
        {
            DocumentId = harness.DocumentId
        };

        // Act
        var result = await harness.Overview.Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.ShouldHaveSingleItem().Hold.Id.ShouldBe(released.Id);
        result.Value.IsLineageRestrained.ShouldBe(false);
    }

    [Fact]
    public async Task Overview_without_a_document_does_not_report_lineage_restraint()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        _ = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));

        // Act
        var result = await harness.Overview.Handle(DocumentHoldReadTestData.Query(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Items.ShouldHaveSingleItem();
        result.Value.IsLineageRestrained.ShouldBeNull();
    }

    [Fact]
    public async Task List_of_an_unknown_document_is_not_found()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        _ = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));

        // Act
        var result = await harness.List.Handle(
            new ListDocumentHoldsQuery(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Place_without_an_audit_context_is_rejected_before_any_hold_is_stored()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var command = harness.CreatePlaceCommand() with
        {
            AuditContext = null!
        };

        // Act
        var result = await harness.Place.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.AuditContextRequired().ErrorDetails);
        command.AuditOperation.ShouldBe(DocumentAuditOperation.PlaceHold);
        command.TakeRejectionAudit().ShouldBeNull();
        harness.Store.Holds.ShouldBeEmpty();
        harness.AuditStore.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Release_without_an_audit_context_is_rejected_and_leaves_the_hold_restraining()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var hold = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(30));
        var command = harness.CreateReleaseCommand(hold.Id) with
        {
            AuditContext = null!
        };

        // Act
        var result = await harness.Release.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.AuditContextRequired().ErrorDetails);
        command.AuditOperation.ShouldBe(DocumentAuditOperation.ReleaseHold);
        command.TakeRejectionAudit().ShouldBeNull();
        hold.IsReleased.ShouldBeFalse();
        harness.Releases.Requests.ShouldBeEmpty();
    }
}
