using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHoldReleaseHistoryEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid HoldId = Guid.CreateVersion7();
    private static readonly Guid LineageId = Guid.CreateVersion7();
    private static readonly Guid RequestId = Guid.CreateVersion7();

    [Fact]
    public void HoldReleaseProposed_keeps_every_field_that_makes_the_request_pending_again()
    {
        // Act
        var entry = DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2)).Value;

        // Assert
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.OccurredAt).ShouldBe((DocumentDispositionKind.HoldReleaseProposed, HoldId, LineageId, Now));
        (entry.ReleaseRequestId, entry.ActorId, entry.ReasonCode, entry.ActiveStaffCount).ShouldBe((RequestId, "actor-0001", "reason.case-closed", 2));
        entry.HoldBasis.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
    }

    [Fact]
    public void HoldReleaseWithdrawn_names_the_request_the_hold_and_the_withdrawing_actor()
    {
        // Act
        var entry = DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, RequestId, "actor-0002", Now).Value;

        // Assert
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.OccurredAt).ShouldBe((DocumentDispositionKind.HoldReleaseWithdrawn, HoldId, LineageId, Now));
        (entry.ReleaseRequestId, entry.ActorId).ShouldBe((RequestId, "actor-0002"));
        entry.ReasonCode.ShouldBeNull();
        entry.ActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public void HoldReleased_by_a_request_names_the_request_and_the_approval_staff_count()
    {
        // Act
        var entry = DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, 2).Value;
        var withoutRequest = DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now).Value;

        // Assert
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.ActorId, entry.ReasonCode, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.HoldReleased, HoldId, LineageId, "actor-0002", "reason.case-closed", Now));
        (entry.ReleaseRequestId, entry.ActiveStaffCount).ShouldBe((RequestId, 2));
        withoutRequest.ReleaseRequestId.ShouldBeNull();
        withoutRequest.ActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public void Release_request_factories_reject_empty_identifiers_blank_codes_negative_counts_and_non_UTC_times()
    {
        // Arrange
        var local = Now.ToOffset(TimeSpan.FromHours(-3));

        // Act
        Result[] results =
        [
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { RequestId = Guid.Empty }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { HoldId = Guid.Empty }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { DocumentLineageId = Guid.Empty }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { ProposedBy = " " }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { ReasonCode = "" }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { ProposedAt = local }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2) with { ActiveStaffCount = -1 }).ConvertError(),
            DocumentDispositionEntry.HoldReleaseWithdrawn(Guid.Empty, LineageId, RequestId, "actor-0002", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, Guid.Empty, RequestId, "actor-0002", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, Guid.Empty, "actor-0002", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, RequestId, "", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, RequestId, "actor-0002", local).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, Guid.Empty, 2).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, -1).ConvertError(),
            DocumentDispositionEntry.HoldReleased(Guid.Empty, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, 2).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "", "reason.case-closed", Now, RequestId, 2).ConvertError(),
        ];

        // Assert
        foreach (var result in results)
        {
            result.IsFailure.ShouldBeTrue();
            result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["dispositionEntry"]);
        }
    }

    [Fact]
    public async Task ApplyTo_restores_a_proposed_request_withdraws_a_withdrawn_one_and_decides_the_request_a_release_names()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget();
        DocumentDispositionEntry[] entries =
        [
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2)).Value,
            DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, RequestId, "actor-0002", Now).Value,
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, 2).Value,
        ];
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcomes = new List<DocumentReplayOutcome>();
        foreach (var entry in entries)
        {
            outcomes.Add(await entry.ApplyTo(target, ct));
        }

        // Assert
        outcomes.ShouldBe(Enumerable.Repeat(DocumentReplayOutcome.Applied, entries.Length));
        target.Calls.ShouldBe(
        [
            $"restore-release-request {RequestId:N}",
            $"withdraw-release-request {RequestId:N}",
            $"release-hold {HoldId:N} actor-0002 reason.case-closed",
            $"approve-release-request {RequestId:N} actor-0002 2",
        ]);
        target.RestoredProposal.ShouldBe(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2));
    }

    [Fact]
    public async Task ApplyTo_does_not_decide_the_request_of_a_release_whose_hold_the_restore_lacks()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget { Outcome = DocumentReplayOutcome.Missing };
        var entry = DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, 2).Value;

        // Act
        var outcome = await entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        target.Calls.ShouldBe([$"release-hold {HoldId:N} actor-0002 reason.case-closed"]);
    }

    [Fact]
    public void ReplayOrder_puts_entries_of_one_instant_in_the_order_one_change_writes_them()
    {
        // Arrange
        var earlier = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, Now.AddMinutes(-1)).Value;
        var removal = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, Now).Value;
        var released = DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now, RequestId, 1).Value;
        var withdrawn = DocumentDispositionEntry.HoldReleaseWithdrawn(HoldId, LineageId, RequestId, "actor-0002", Now).Value;
        var proposed = DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(RequestId, HoldId, LineageId, Now, 2)).Value;
        var placed = DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now)).Value;
        DocumentDispositionEntry[] entries = [removal, released, withdrawn, proposed, placed, earlier];

        // Act
        var ordered = entries.Order(DocumentDispositionEntry.ReplayOrder).ToArray();

        // Assert
        ordered.ShouldBe([earlier, placed, proposed, withdrawn, released, removal]);
    }
}
