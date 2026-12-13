using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

public sealed class SubjectErasurePlanTests
{
    private static readonly DateTime CreatedAt = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void An_unheld_subject_erases_unfinalized_revisions_and_keeps_finalized_ones_as_a_retention_exception()
    {
        // Arrange
        var lineage = Guid.CreateVersion7();
        var draft = SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.InReview, finalizedAt: null);
        var finalized = SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.Finalized, CreatedAt);
        var superseded = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.Superseded, CreatedAt);
        var inventory = new SubjectRecordInventory(Guid.CreateVersion7(), [draft, finalized, superseded], []);

        // Act
        var plan = SubjectErasurePlan.For(inventory, new HashSet<Guid>());
        var outcome = plan.Complete(1);

        // Assert
        plan.Refusal.ShouldBeNull();
        plan.DraftRevisionIds.ShouldBe([draft.DocumentId]);
        plan.RetainedFinalizedRevisions.ShouldBe(2);
        outcome.ShouldBe(SubjectErasureOutcome.Erased(1, 2));
    }

    [Fact]
    public void A_hold_on_any_of_the_subjects_lineages_refuses_the_whole_erasure()
    {
        // Arrange
        var held = Guid.CreateVersion7();
        var inventory = new SubjectRecordInventory(
            Guid.CreateVersion7(),
            [SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentLifecycleStatus.DraftGenerated, null), SubjectRequestTestData.Document(held, DocumentLifecycleStatus.Finalized, CreatedAt)], []);

        // Act
        var plan = SubjectErasurePlan.For(inventory, new HashSet<Guid> { held });

        // Assert
        plan.Refusal.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
        plan.DraftRevisionIds.ShouldBeEmpty();
        plan.Complete(0).ShouldBe(SubjectErasureOutcome.Refused(SubjectRequestRefusalReason.DispositionHold));
    }

    [Fact]
    public void The_inventory_lists_each_document_lineage_once()
    {
        // Arrange
        var lineage = Guid.CreateVersion7();
        var inventory = new SubjectRecordInventory(
            Guid.CreateVersion7(),
            [SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.Finalized, CreatedAt), SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.DraftGenerated, null)], []);

        // Act
        var lineages = inventory.DocumentLineageIds;

        // Assert
        lineages.ShouldHaveSingleItem().ShouldBe(lineage);
    }


    [Fact]
    public void A_pending_or_confirmed_booking_refuses_the_erasure_after_the_hold_check()
    {
        // Arrange
        var lineage = Guid.CreateVersion7();
        var documents = new[] { SubjectRequestTestData.Document(lineage, DocumentLifecycleStatus.DraftGenerated, null) };
        var active = new SubjectRecordInventory(Guid.CreateVersion7(), documents, [SubjectRequestTestData.Booking(BookingStatus.Confirmed)]);
        var pending = new SubjectRecordInventory(Guid.CreateVersion7(), [], [SubjectRequestTestData.Booking(BookingStatus.Pending)]);

        // Act
        var activePlan = SubjectErasurePlan.For(active, new HashSet<Guid>());
        var pendingPlan = SubjectErasurePlan.For(pending, new HashSet<Guid>());
        var heldPlan = SubjectErasurePlan.For(active, new HashSet<Guid> { lineage });

        // Assert
        activePlan.Refusal.ShouldBe(SubjectRequestRefusalReason.ActiveBooking);
        activePlan.DraftRevisionIds.ShouldBeEmpty();
        activePlan.AnonymizesCustomer.ShouldBeFalse();
        activePlan.CoveredBookingIds.ShouldBeEmpty();
        pendingPlan.Refusal.ShouldBe(SubjectRequestRefusalReason.ActiveBooking);
        heldPlan.Refusal.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
    }

    [Fact]
    public void Closed_bookings_have_their_notes_erased_and_their_financial_records_restricted()
    {
        // Arrange
        var withNotes = SubjectRequestTestData.Booking(BookingStatus.Completed, hasNotes: true, hasFinancialRecords: true);
        var cancelled = SubjectRequestTestData.Booking(BookingStatus.Cancelled, hasNotes: false, hasFinancialRecords: true);
        var inventory = new SubjectRecordInventory(Guid.CreateVersion7(), [], [withNotes, cancelled]);

        // Act
        var plan = SubjectErasurePlan.For(inventory, new HashSet<Guid>());
        var outcome = plan.Complete(0, erasedBookingNotes: 1, customerAnonymized: true);

        // Assert
        plan.Refusal.ShouldBeNull();
        plan.AnonymizesCustomer.ShouldBeTrue();
        plan.BookingIdsWithNotes.ShouldBe([withNotes.BookingId]);
        plan.CoveredBookingIds.ShouldBe([withNotes.BookingId, cancelled.BookingId]);
        plan.RestrictedFinancialRecords.ShouldBe(2);
        outcome.ShouldBe(SubjectErasureOutcome.Erased(0, 0, customerAnonymized: true, erasedBookingNotes: 1, restrictedFinancialRecords: 2));
    }
}
