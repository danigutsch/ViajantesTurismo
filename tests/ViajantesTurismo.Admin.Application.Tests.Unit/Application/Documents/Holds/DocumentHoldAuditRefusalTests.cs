using SharedKernel.DispositionHold;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHoldAuditRefusalTests
{
    [Fact]
    public async Task Place_returns_the_audit_failure_when_the_placement_evidence_cannot_be_formed()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        harness.Query.LineageByDocument[Guid.Empty] = harness.LineageId;
        var command = harness.CreatePlaceCommand() with
        {
            DocumentId = Guid.Empty
        };

        // Act
        var result = await harness.Place.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.AuditStore.Records.ShouldBeEmpty();
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Place_is_not_found_when_the_lineage_disappears_while_the_hold_is_stored()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var query = new VanishingLineageHoldQuery(harness.Query, resolvedLookups: 1);
        var handler = new PlaceDocumentHoldCommandHandler(
            query, harness.Store, harness.Clock, new DocumentAuditWriter(harness.AuditStore, harness.UnitOfWork, harness.Clock), harness.History);
        var command = harness.CreatePlaceCommand();

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var rejection = command.TakeRejectionAudit().ShouldNotBeNull();
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        rejection.DocumentId.ShouldBeNull();
        harness.AuditStore.Records.ShouldBeEmpty();
        harness.History.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sole_admin_release_returns_the_audit_failure_when_the_release_evidence_cannot_be_formed()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        harness.Query.LineageByDocument[Guid.Empty] = harness.LineageId;
        var command = harness.CreateReleaseCommand(placed.Value.Id) with
        {
            DocumentId = Guid.Empty
        };

        // Act
        var result = await harness.Release.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.AuditStore.Records.ShouldHaveSingleItem().Operation.ShouldBe(DocumentAuditOperation.PlaceHold);
    }

    [Fact]
    public async Task A_release_proposal_returns_the_audit_failure_when_the_proposal_evidence_cannot_be_formed()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        harness.Query.LineageByDocument[Guid.Empty] = harness.LineageId;
        var command = harness.CreateReleaseCommand(placed.Value.Id) with
        {
            DocumentId = Guid.Empty
        };

        // Act
        var result = await harness.Release.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.AuditStore.Records.ShouldHaveSingleItem().Operation.ShouldBe(DocumentAuditOperation.PlaceHold);
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task A_withdrawal_returns_the_audit_failure_when_the_withdrawal_evidence_cannot_be_formed()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var recordsBefore = harness.AuditStore.Records.Count;
        harness.Query.LineageByDocument[Guid.Empty] = harness.LineageId;
        var command = harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId) with
        {
            DocumentId = Guid.Empty
        };

        // Act
        var result = await harness.WithdrawRelease.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.AuditStore.Records.Count.ShouldBe(recordsBefore);
    }

    [Fact]
    public async Task A_withdrawal_that_loses_to_an_approval_is_a_state_conflict_and_keeps_the_request()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var decided = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), placed.Value.Id, harness.LineageId, DocumentHoldHarness.ActorId, "reason.case-closed", harness.Now, ActiveStaff.Of([DocumentHoldHarness.ActorId])).Value;
        var releases = new DecidedReleaseStore(decided);
        var handler = new WithdrawDocumentHoldReleaseCommandHandler(
            harness.Query, harness.Store, releases, harness.Clock, new DocumentAuditWriter(harness.AuditStore, harness.UnitOfWork, harness.Clock), harness.History);
        var command = harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId);

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        decided.IsPending.ShouldBeFalse();
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        releases.Removed.ShouldBeFalse();
    }

    [Fact]
    public async Task Completing_a_release_for_a_request_that_is_still_pending_is_a_server_fault()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var pending = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), placed.Value.Id, harness.LineageId, DocumentHoldHarness.ActorId, "reason.case-closed", harness.Now,
            ActiveStaff.Of([DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId])).Value;
        var auditWriter = new DocumentAuditWriter(harness.AuditStore, harness.UnitOfWork, harness.Clock);

        // Act
        Func<Task> complete = () => DocumentHoldRelease.Complete(
            placed.Value, pending, harness.DocumentId, DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.ActorId), auditWriter, harness.History, ct);

        // Assert
        pending.IsPending.ShouldBeTrue();
        await complete.ShouldThrow<InvalidOperationException>();
        placed.Value.IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task A_release_history_entry_of_a_hold_that_is_not_released_is_a_server_fault()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), TestContext.Current.CancellationToken);
        var approved = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), placed.Value.Id, harness.LineageId, DocumentHoldHarness.ActorId, "reason.case-closed", harness.Now, ActiveStaff.Of([DocumentHoldHarness.ActorId])).Value;

        // Act
        Action describe = () => DocumentDispositionHistoryRecords.Released(placed.Value, approved);

        // Assert
        approved.IsPending.ShouldBeFalse();
        describe.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public async Task A_release_history_entry_for_a_request_that_was_never_approved_is_a_server_fault()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var pending = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), placed.Value.Id, harness.LineageId, DocumentHoldHarness.ActorId, "reason.case-closed", harness.Now,
            ActiveStaff.Of([DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId])).Value;

        // Act
        Action describe = () => DocumentDispositionHistoryRecords.Released(placed.Value, pending);

        // Assert
        placed.Value.IsReleased.ShouldBeTrue();
        describe.ShouldThrow<InvalidOperationException>();
    }

    [Theory]
    [InlineData("other-kind", "0123456789abcdef0123456789abcdef")]
    [InlineData("document-lineage", "not-a-lineage-key")]
    public void A_scope_that_names_no_document_lineage_yields_no_lineage_ID(string kind, string key)
    {
        // Arrange
        var scope = DispositionScope.From(kind, key);

        // Act
        var found = DocumentHoldScopes.TryGetLineageId(scope, out var lineageId);

        // Assert
        found.ShouldBeFalse();
        lineageId.ShouldBe(Guid.Empty);
    }
}
