using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.UnitTests.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Application.Documents.Holds;

public sealed class DocumentHoldHistoryTests
{
    [Fact]
    public async Task Placing_a_hold_appends_a_placement_entry_that_can_re_establish_it()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Assert
        var hold = placed.Value;
        var entry = harness.History.Entries.ShouldHaveSingleItem();
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.HoldPlaced, hold.Id, harness.LineageId, harness.Now));
        (entry.HoldBasis, entry.PurposeCode, entry.AuthorityReference, entry.ActorId)
            .ShouldBe((hold.Basis.ToString(), hold.PurposeCode, hold.AuthorityReference, hold.PlacedBy));
        (entry.EffectiveFrom, entry.ReviewDueAt, entry.ExpiresAt).ShouldBe((hold.EffectiveFrom, hold.ReviewDueAt, hold.ExpiresAt));
    }

    [Fact]
    public async Task A_rejected_placement_appends_nothing()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(purposeCode: "not valid"), ct);

        // Assert
        placed.IsFailure.ShouldBeTrue();
        harness.History.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sole_admin_release_appends_a_release_entry_with_the_actor_and_reason()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Act
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Assert
        released.IsSuccess.ShouldBeTrue();
        harness.History.Entries.Select(entry => entry.Kind).ShouldBe([DocumentDispositionKind.HoldPlaced, DocumentDispositionKind.HoldReleased]);
        var entry = harness.History.Entries[^1];
        (entry.TargetId, entry.DocumentLineageId, entry.ActorId, entry.ReasonCode, entry.OccurredAt)
            .ShouldBe((placed.Value.Id, harness.LineageId, released.Value.ReleasedBy, released.Value.ReleaseReasonCode, released.Value.ReleasedAt!.Value));
    }

    [Fact]
    public async Task With_two_active_members_only_the_approved_release_appends_an_entry()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Act
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var afterProposal = harness.History.Entries.Count;
        var approved = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId), ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        afterProposal.ShouldBe(1);
        var entry = harness.History.Entries.Where(item => item.Kind == DocumentDispositionKind.HoldReleased).ShouldHaveSingleItem();
        entry.ActorId.ShouldBe(DocumentHoldHarness.SecondActorId);
    }
}
