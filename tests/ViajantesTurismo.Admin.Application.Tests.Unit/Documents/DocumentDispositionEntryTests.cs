using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid HoldId = Guid.CreateVersion7();
    private static readonly Guid LineageId = Guid.CreateVersion7();
    private const string Scope = "admin.documents.generate-contract-draft:booking";
    private const string Key = "expired-entry-1";

    [Fact]
    public void HoldPlaced_keeps_the_hold_snapshot_lineage_and_time()
    {
        // Arrange
        var placement = DocumentDispositionTestData.Placement(HoldId, LineageId, Now);

        // Act
        var result = DocumentDispositionEntry.HoldPlaced(placement);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = result.Value;
        entry.Kind.ShouldBe(DocumentDispositionKind.HoldPlaced);
        entry.TargetId.ShouldBe(HoldId);
        entry.DocumentLineageId.ShouldBe(LineageId);
        entry.OccurredAt.ShouldBe(Now);
        entry.HoldBasis.ShouldBe("LegalClaim");
        entry.PurposeCode.ShouldBe("purpose.claim-001");
        entry.AuthorityReference.ShouldBe("authority:case-0001");
        entry.ActorId.ShouldBe("actor-0001");
        entry.ReasonCode.ShouldBeNull();
        entry.EffectiveFrom.ShouldBe(Now);
        entry.ReviewDueAt.ShouldBe(Now.AddDays(90));
        entry.ExpiresAt.ShouldBeNull();
        entry.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void HoldPlaced_keeps_a_UTC_expiry()
    {
        // Arrange
        var expiresAt = Now.AddDays(365);
        var placement = DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with
        {
            ExpiresAt = expiresAt
        };

        // Act
        var result = DocumentDispositionEntry.HoldPlaced(placement);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ExpiresAt.ShouldBe(expiresAt);
    }

    [Fact]
    public void HoldReleased_keeps_the_releasing_actor_reason_and_time()
    {
        // Act
        var result = DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = result.Value;
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.ActorId, entry.ReasonCode, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.HoldReleased, HoldId, (Guid?)LineageId, "actor-0002", "reason.case-closed", Now));
        entry.HoldBasis.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
    }

    [Fact]
    public void Removal_entries_name_only_the_record_its_lineage_and_time()
    {
        // Arrange
        var recordId = Guid.CreateVersion7();

        // Act
        var purged = DocumentDispositionEntry.DraftRevisionPurged(recordId, LineageId, Now).Value;
        var erased = DocumentDispositionEntry.DraftRevisionErased(recordId, LineageId, Now).Value;
        var audit = DocumentDispositionEntry.AuditRecordPurged(recordId, null, Now).Value;

        // Assert
        (purged.Kind, purged.TargetId, purged.DocumentLineageId).ShouldBe((DocumentDispositionKind.DraftRevisionPurged, recordId, LineageId));
        (erased.Kind, erased.TargetId).ShouldBe((DocumentDispositionKind.DraftRevisionErased, recordId));
        (audit.Kind, audit.TargetId, audit.DocumentLineageId).ShouldBe((DocumentDispositionKind.AuditRecordPurged, recordId, null));
        foreach (var entry in new[] { purged, erased, audit })
        {
            entry.ActorId.ShouldBeNull();
            entry.HoldBasis.ShouldBeNull();
            entry.OccurredAt.ShouldBe(Now);
        }
    }

    [Fact]
    public void IdempotencyEntryPurged_names_the_removed_entry_its_lineage_and_time()
    {
        // Act
        var entry = DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key, LineageId, Now).Value;
        var unowned = DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key, null, Now).Value;
        var otherKey = DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key[..^1] + "0", LineageId, Now).Value;
        var otherScope = DocumentDispositionEntry.IdempotencyEntryPurged(Scope + "-2", Key, LineageId, Now).Value;

        // Assert
        (entry.Kind, entry.IdempotencyScope, entry.IdempotencyKey, entry.DocumentLineageId, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.IdempotencyEntryPurged, Scope, Key, (Guid?)LineageId, Now));
        unowned.DocumentLineageId.ShouldBeNull();
        entry.TargetId.ShouldNotBe(Guid.Empty);
        unowned.TargetId.ShouldBe(entry.TargetId);
        otherKey.TargetId.ShouldNotBe(entry.TargetId);
        otherScope.TargetId.ShouldNotBe(entry.TargetId);
        unowned.Id.ShouldNotBe(entry.Id);
        entry.ActorId.ShouldBeNull();
        entry.HoldBasis.ShouldBeNull();
    }

    [Fact]
    public void Erasure_entries_name_only_the_customer_or_booking_the_fixed_reason_code_and_the_time()
    {
        // Arrange
        var customerId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();

        // Act
        var anonymized = DocumentDispositionEntry.CustomerAnonymized(customerId, Now).Value;
        var staffText = DocumentDispositionEntry.BookingStaffTextErased(bookingId, Now).Value;

        // Assert
        (anonymized.Kind, anonymized.TargetId).ShouldBe((DocumentDispositionKind.CustomerAnonymized, customerId));
        (staffText.Kind, staffText.TargetId).ShouldBe((DocumentDispositionKind.BookingStaffTextErased, bookingId));
        foreach (var entry in new[] { anonymized, staffText })
        {
            (entry.OccurredAt, entry.ReasonCode, entry.DocumentLineageId, entry.ActorId)
                .ShouldBe((Now, DocumentDispositionEntry.SubjectErasureReasonCode, null, null));
            entry.HoldBasis.ShouldBeNull();
            entry.PurposeCode.ShouldBeNull();
            entry.AuthorityReference.ShouldBeNull();
            entry.IdempotencyScope.ShouldBeNull();
            entry.IdempotencyKey.ShouldBeNull();
        }
    }

    [Fact]
    public void Other_entries_name_no_idempotency_entry()
    {
        // Act
        var audit = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, Now).Value;

        // Assert
        audit.IdempotencyScope.ShouldBeNull();
        audit.IdempotencyKey.ShouldBeNull();
    }

    [Fact]
    public void Factories_reject_empty_identifiers_blank_codes_and_non_UTC_times()
    {
        // Arrange
        var local = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.FromHours(-3));

        // Act
        Result[] results =
        [
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { HoldId = Guid.Empty }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { DocumentLineageId = Guid.Empty }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { PurposeCode = " " }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { Basis = new string('B', DocumentDispositionLimits.MaxBasisLength + 1) }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { PlacedAt = local }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { ExpiresAt = local }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { AuthorityReference = " " }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { PlacedBy = "" }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { EffectiveFrom = local }).ConvertError(),
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(HoldId, LineageId, Now) with { ReviewDueAt = local }).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", new string('r', DocumentDispositionLimits.MaxCodeLength + 1), Now).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "", "reason.case-closed", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleased(Guid.Empty, LineageId, "actor-0002", "reason.case-closed", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, Guid.Empty, "actor-0002", "reason.case-closed", Now).ConvertError(),
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", local).ConvertError(),
            DocumentDispositionEntry.DraftRevisionPurged(Guid.Empty, LineageId, Now).ConvertError(),
            DocumentDispositionEntry.DraftRevisionErased(Guid.CreateVersion7(), Guid.Empty, Now).ConvertError(),
            DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), null, local).ConvertError(),
            DocumentDispositionEntry.AuditRecordPurged(Guid.Empty, LineageId, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(" ", Key, LineageId, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(Scope, "", LineageId, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(new string('s', DocumentDispositionLimits.MaxIdempotencyScopeLength + 1), Key, LineageId, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(Scope, new string('k', DocumentDispositionLimits.MaxIdempotencyKeyLength + 1), LineageId, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key, Guid.Empty, Now).ConvertError(),
            DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key, LineageId, local).ConvertError(),
            DocumentDispositionEntry.CustomerAnonymized(Guid.Empty, Now).ConvertError(),
            DocumentDispositionEntry.CustomerAnonymized(Guid.CreateVersion7(), local).ConvertError(),
            DocumentDispositionEntry.BookingStaffTextErased(Guid.Empty, Now).ConvertError(),
            DocumentDispositionEntry.BookingStaffTextErased(Guid.CreateVersion7(), local).ConvertError(),
        ];

        // Assert
        foreach (var result in results)
        {
            result.IsFailure.ShouldBeTrue();
            result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["dispositionEntry"]);
        }
    }

    [Fact]
    public async Task ApplyTo_sends_each_entry_to_the_matching_restore_operation()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget();
        var recordId = Guid.CreateVersion7();
        var placement = DocumentDispositionTestData.Placement(HoldId, LineageId, Now);
        DocumentDispositionEntry[] entries =
        [
            DocumentDispositionEntry.HoldPlaced(placement).Value,
            DocumentDispositionEntry.HoldReleased(HoldId, LineageId, "actor-0002", "reason.case-closed", Now).Value,
            DocumentDispositionEntry.DraftRevisionPurged(recordId, LineageId, Now).Value,
            DocumentDispositionEntry.DraftRevisionErased(recordId, LineageId, Now).Value,
            DocumentDispositionEntry.AuditRecordPurged(recordId, LineageId, Now).Value,
            DocumentDispositionEntry.IdempotencyEntryPurged(Scope, Key, LineageId, Now).Value,
            DocumentDispositionEntry.CustomerAnonymized(recordId, Now).Value,
            DocumentDispositionEntry.BookingStaffTextErased(recordId, Now).Value,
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
            $"restore-hold {HoldId:N}",
            $"release-hold {HoldId:N} actor-0002 reason.case-closed",
            $"remove-draft {recordId:N}",
            $"remove-draft {recordId:N}",
            $"remove-audit {recordId:N}",
            $"remove-idempotency {Scope} {Key}",
            $"anonymize-customer {recordId:N} {Now:O}",
            $"erase-booking-text {recordId:N}",
        ]);
        target.RestoredPlacement.ShouldBe(placement);
    }

    [Fact]
    public async Task ApplyTo_rejects_an_entry_of_an_unknown_kind_without_calling_the_target()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget();
        var entry = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, Now).Value;
        var kind = typeof(DocumentDispositionEntry).GetProperty(nameof(DocumentDispositionEntry.Kind)).ShouldNotBeNull();
        kind.SetValue(entry, (DocumentDispositionKind)99);
        Func<Task> apply = () => entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Act
        var exception = await apply.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("unknown kind", StringComparison.Ordinal);
        target.Calls.ShouldBeEmpty();
    }
}
