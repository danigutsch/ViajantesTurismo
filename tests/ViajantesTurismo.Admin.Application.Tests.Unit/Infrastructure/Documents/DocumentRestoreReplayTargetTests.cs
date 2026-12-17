using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayTargetTests
{
    [Fact]
    public async Task RestoreHold_reports_already_applied_and_adds_nothing_when_the_hold_exists()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var lineageId = Guid.CreateVersion7();
        var hold = scenario.AddHold(lineageId);
        var placement = DocumentDispositionTestData.Placement(hold.Id, lineageId, DocumentRestoreReplayTargetScenario.Now);

        // Act
        var outcome = await scenario.Target.RestoreHold(placement, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        scenario.TracksAnyHold.ShouldBeFalse();
    }

    [Fact]
    public async Task RemoveIdempotencyEntry_applies_once_and_then_reports_already_applied()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var ct = TestContext.Current.CancellationToken;
        var operation = new IdempotencyOperation(IdempotencyScope.From("documents:finalize"), IdempotencyKey.From("key-1"));
        scenario.Idempotency.Seed(new IdempotencyEntry(
            operation, IdempotencyEntryState.Completed, DocumentRestoreReplayTargetScenario.Now, DocumentRestoreReplayTargetScenario.Now, "fingerprint"));

        // Act
        var first = await scenario.Target.RemoveIdempotencyEntry("documents:finalize", "key-1", ct);
        var repeated = await scenario.Target.RemoveIdempotencyEntry("documents:finalize", "key-1", ct);

        // Assert
        first.ShouldBe(DocumentReplayOutcome.Applied);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        scenario.Idempotency.Find(operation).ShouldBeNull();
    }

    [Theory]
    [InlineData("NotABasis")]
    [InlineData("legalclaim")]
    [InlineData("99")]
    public async Task RestoreHold_rejects_a_placement_whose_basis_is_not_a_defined_hold_basis(string basis)
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var placement = DocumentDispositionTestData.Placement(
            Guid.CreateVersion7(), Guid.CreateVersion7(), DocumentRestoreReplayTargetScenario.Now) with
        {
            Basis = basis
        };
        Func<Task> restore = () => scenario.Target.RestoreHold(placement, TestContext.Current.CancellationToken);

        // Act
        var exception = await restore.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("unknown hold basis", StringComparison.Ordinal);
        scenario.TracksAnyHold.ShouldBeFalse();
    }

    [Fact]
    public async Task ReleaseHold_reports_missing_when_the_restore_has_no_such_hold()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            Guid.CreateVersion7(), "actor-0002", "reason.case-closed", DocumentRestoreReplayTargetScenario.Now, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
    }

    [Fact]
    public async Task ReleaseHold_releases_an_active_hold_with_the_recorded_actor_reason_and_time()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var releasedAt = DocumentRestoreReplayTargetScenario.Now.AddDays(1);

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            hold.Id, "actor-0002", "reason.case-closed", releasedAt, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        (hold.ReleasedBy, hold.ReleaseReasonCode, hold.ReleasedAt).ShouldBe(("actor-0002", "reason.case-closed", (DateTimeOffset?)releasedAt));
    }

    [Fact]
    public async Task ReleaseHold_reports_already_applied_and_keeps_the_original_release()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var releasedAt = DocumentRestoreReplayTargetScenario.Now.AddDays(1);
        hold.Release("actor-0002", "reason.case-closed", releasedAt);

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            hold.Id, "actor-0003", "reason.other", releasedAt.AddDays(1), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        (hold.ReleasedBy, hold.ReleaseReasonCode, hold.ReleasedAt).ShouldBe(("actor-0002", "reason.case-closed", (DateTimeOffset?)releasedAt));
    }

    [Fact]
    public async Task RemoveDraftRevision_reports_already_applied_when_the_revision_is_absent()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();

        // Act
        var outcome = await scenario.Target.RemoveDraftRevision(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
    }

    [Fact]
    public async Task RemoveDraftRevision_reports_missing_and_keeps_a_finalized_revision()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var ct = TestContext.Current.CancellationToken;
        var revisionId = await scenario.AddFinalizedRevision(ct);

        // Act
        var outcome = await scenario.Target.RemoveDraftRevision(revisionId, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        var kept = await scenario.HasRevision(revisionId, ct);
        kept.ShouldBeTrue();
    }

    [Fact]
    public async Task AnonymizeCustomer_anonymizes_the_profile_with_the_recorded_instant()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var customer = scenario.AddCustomer();
        var anonymizedAt = DocumentRestoreReplayTargetScenario.Now.AddMinutes(-3);

        // Act
        var outcome = await scenario.Target.AnonymizeCustomer(customer.Id, anonymizedAt, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        customer.AnonymizedAt.ShouldBe(anonymizedAt);
        customer.PersonalInfo.FirstName.ShouldBe(Customer.AnonymizedText);
    }

    [Fact]
    public async Task AnonymizeCustomer_reports_already_applied_for_an_absent_or_anonymized_profile_and_keeps_the_original_instant()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var customer = scenario.AddCustomer();
        var original = DocumentRestoreReplayTargetScenario.Now.AddDays(-1);
        customer.Anonymize(original).IsSuccess.ShouldBeTrue();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var anonymized = await scenario.Target.AnonymizeCustomer(customer.Id, DocumentRestoreReplayTargetScenario.Now, ct);
        var absent = await scenario.Target.AnonymizeCustomer(Guid.CreateVersion7(), DocumentRestoreReplayTargetScenario.Now, ct);

        // Assert
        anonymized.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        absent.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        customer.AnonymizedAt.ShouldBe(original);
    }

    [Fact]
    public async Task EraseBookingStaffText_clears_the_notes_and_the_discount_reason_and_keeps_the_discount()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var booking = scenario.AddCompletedBooking("Synthetic staff text");
        var totalPrice = booking.TotalPrice;

        // Act
        var outcome = await scenario.Target.EraseBookingStaffText(booking.Id, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        booking.HasStaffText.ShouldBeFalse();
        booking.Notes.ShouldBeNull();
        booking.Discount.Reason.ShouldBeNull();
        booking.Discount.Amount.ShouldBe(10m);
        booking.TotalPrice.ShouldBe(totalPrice);
    }

    [Fact]
    public async Task EraseBookingStaffText_reports_already_applied_for_an_absent_booking_and_one_without_staff_text()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var booking = scenario.AddCompletedBooking(notes: null);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var withoutText = await scenario.Target.EraseBookingStaffText(booking.Id, ct);
        var absent = await scenario.Target.EraseBookingStaffText(Guid.CreateVersion7(), ct);

        // Assert
        withoutText.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        absent.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        booking.HasStaffText.ShouldBeFalse();
    }
}
