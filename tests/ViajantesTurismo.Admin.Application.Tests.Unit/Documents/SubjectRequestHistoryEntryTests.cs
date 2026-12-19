using System.Reflection;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class SubjectRequestHistoryEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid CaseId = Guid.CreateVersion7();
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly SubjectRequestRecordedChange Opened =
        new(CaseId, CustomerId, SubjectRequestKind.Erasure, SubjectRequestAction.Opened, "admin-0001", Now);

    private static readonly SubjectRequestRecordedChange[] Lifecycle =
    [
        Opened,
        Opened with { Action = SubjectRequestAction.IdentityVerified, VerificationMethod = IdentityVerificationMethod.RepresentativeAuthority },
        Opened with { Action = SubjectRequestAction.ExportDelivered, Kind = SubjectRequestKind.Access },
        Opened with { Action = SubjectRequestAction.ErasureRequested, ActiveStaffCount = 2 },
        Opened with { Action = SubjectRequestAction.ErasureCompleted, ActorId = "staff-0002", ActiveStaffCount = 2 },
        Opened with { Action = SubjectRequestAction.ErasureRefused, ActiveStaffCount = 1, RefusalReason = SubjectRequestRefusalReason.DispositionHold },
        Opened with { Action = SubjectRequestAction.Rejected, RejectionReasonCode = "reason.unverified" },
    ];

    [Fact]
    public void SubjectRequestChanged_names_the_case_the_subject_the_right_and_the_actor_and_keeps_the_detail_of_each_change()
    {
        // Arrange
        DocumentDispositionKind[] kinds =
        [
            DocumentDispositionKind.SubjectRequestOpened,
            DocumentDispositionKind.SubjectIdentityVerified,
            DocumentDispositionKind.SubjectAccessExportDelivered,
            DocumentDispositionKind.SubjectErasureRequested,
            DocumentDispositionKind.SubjectErasureCompleted,
            DocumentDispositionKind.SubjectErasureRefused,
            DocumentDispositionKind.SubjectRequestRejected,
        ];

        // Act
        var entries = Lifecycle.Select(change => DocumentDispositionEntry.SubjectRequestChanged(change).Value).ToArray();

        // Assert
        entries.Select(entry => entry.Kind).ShouldBe(kinds);
        foreach (var (entry, change) in entries.Zip(Lifecycle))
        {
            (entry.TargetId, entry.SubjectCustomerId, entry.SubjectRequestKind, entry.ActorId, entry.OccurredAt)
                .ShouldBe((CaseId, CustomerId, change.Kind.ToString(), change.ActorId, Now));
            entry.ActiveStaffCount.ShouldBe(change.ActiveStaffCount);
            entry.DocumentLineageId.ShouldBeNull();
            entry.PurposeCode.ShouldBeNull();
            entry.AuthorityReference.ShouldBeNull();
            entry.HoldBasis.ShouldBeNull();
            entry.ContentSha256.ShouldBeNull();
        }

        entries[1].VerificationMethod.ShouldBe("RepresentativeAuthority");
        entries[5].ReasonCode.ShouldBe("DispositionHold");
        entries[6].ReasonCode.ShouldBe("reason.unverified");
        entries[0].ReasonCode.ShouldBeNull();
        entries[0].VerificationMethod.ShouldBeNull();
    }

    [Fact]
    public void SubjectRequestChanged_rejects_a_change_that_names_no_case_subject_or_actor_or_lacks_the_detail_a_replay_needs()
    {
        // Arrange
        var verified = Lifecycle[1];
        var requested = Lifecycle[3];
        var refused = Lifecycle[5];
        var rejected = Lifecycle[6];

        // Act
        Result<DocumentDispositionEntry>[] results =
        [
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { Action = (SubjectRequestAction)99 }),
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { CaseId = Guid.Empty }),
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { SubjectCustomerId = Guid.Empty }),
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { Kind = (SubjectRequestKind)99 }),
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { ActorId = " " }),
            DocumentDispositionEntry.SubjectRequestChanged(Opened with { OccurredAt = Now.ToOffset(TimeSpan.FromHours(1)) }),
            DocumentDispositionEntry.SubjectRequestChanged(requested with { ActiveStaffCount = -1 }),
            DocumentDispositionEntry.SubjectRequestChanged(requested with { ActiveStaffCount = null }),
            DocumentDispositionEntry.SubjectRequestChanged(verified with { VerificationMethod = null }),
            DocumentDispositionEntry.SubjectRequestChanged(verified with { VerificationMethod = (IdentityVerificationMethod)99 }),
            DocumentDispositionEntry.SubjectRequestChanged(refused with { RefusalReason = null }),
            DocumentDispositionEntry.SubjectRequestChanged(refused with { RefusalReason = (SubjectRequestRefusalReason)99 }),
            DocumentDispositionEntry.SubjectRequestChanged(refused with { ActiveStaffCount = null }),
            DocumentDispositionEntry.SubjectRequestChanged(rejected with { RejectionReasonCode = null }),
            DocumentDispositionEntry.SubjectRequestChanged(rejected with { RejectionReasonCode = new string('r', DocumentDispositionLimits.MaxCodeLength + 1) }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
        }
    }

    [Fact]
    public async Task ApplyTo_hands_the_recorded_change_back_to_the_replay_target()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget();
        var ct = TestContext.Current.CancellationToken;
        var restored = new List<SubjectRequestRecordedChange>();

        // Act
        foreach (var change in Lifecycle)
        {
            var outcome = await DocumentDispositionEntry.SubjectRequestChanged(change).Value.ApplyTo(target, ct);
            outcome.ShouldBe(DocumentReplayOutcome.Applied);
            restored.Add(target.RestoredSubjectRequestChange.ShouldNotBeNull());
        }

        // Assert
        restored.AsEnumerable().ShouldBe(Lifecycle);
        target.Calls.ShouldBe(Lifecycle.Select(change => $"restore-subject-request {CaseId:N} {change.Action}"));
    }

    [Theory]
    [InlineData(nameof(DocumentDispositionEntry.SubjectRequestKind), "Correction")]
    [InlineData(nameof(DocumentDispositionEntry.SubjectRequestKind), "1")]
    [InlineData(nameof(DocumentDispositionEntry.VerificationMethod), "Telepathy")]
    [InlineData(nameof(DocumentDispositionEntry.ReasonCode), "NotARetentionException")]
    public async Task ApplyTo_refuses_an_entry_whose_recorded_value_this_build_does_not_know(string property, string value)
    {
        // Arrange
        var entry = DocumentDispositionEntry.SubjectRequestChanged(Lifecycle[5] with
        {
            VerificationMethod = IdentityVerificationMethod.KnownContactChannel,
        }).Value;
        typeof(DocumentDispositionEntry).GetProperty(property, BindingFlags.Instance | BindingFlags.Public).ShouldNotBeNull().SetValue(entry, value);
        var target = new RecordingDocumentReplayTarget();
        Func<Task> apply = () => entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Act
        var exception = await apply.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A replayed data-subject request change names an unknown value.");
        target.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void Changes_of_one_instant_replay_from_the_opening_to_the_closing_after_the_erasure_entries()
    {
        // Arrange
        // WHY: a case is completed or refused, never both, so the two decisions share one step.
        var erasure = DocumentDispositionEntry.CustomerAnonymized(CustomerId, Now).Value;
        DocumentDispositionEntry[] inOrder =
        [
            erasure,
            .. Lifecycle.Where(change => change.Action != SubjectRequestAction.ErasureRefused)
                .Select(change => DocumentDispositionEntry.SubjectRequestChanged(change).Value),
        ];
        var earlier = DocumentDispositionEntry.SubjectRequestChanged(Lifecycle[6] with
        {
            OccurredAt = Now.AddSeconds(-1)
        }).Value;

        // Act
        var ordered = inOrder.Reverse().Append(earlier).Order(DocumentDispositionEntry.ReplayOrder).ToArray();

        // Assert
        ordered.Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.SubjectRequestRejected,
            DocumentDispositionKind.CustomerAnonymized,
            DocumentDispositionKind.SubjectRequestOpened,
            DocumentDispositionKind.SubjectIdentityVerified,
            DocumentDispositionKind.SubjectAccessExportDelivered,
            DocumentDispositionKind.SubjectErasureRequested,
            DocumentDispositionKind.SubjectErasureCompleted,
            DocumentDispositionKind.SubjectRequestRejected,
        ]);
    }

    [Fact]
    public void The_replay_order_puts_a_missing_entry_first()
    {
        // Arrange
        var entry = DocumentDispositionEntry.SubjectRequestChanged(Opened).Value;
        var order = DocumentDispositionEntry.ReplayOrder;

        // Act
        var missingFirst = order.Compare(null, entry);
        var presentLast = order.Compare(entry, null);
        var bothMissing = order.Compare(null, null);

        // Assert
        missingFirst.ShouldBe(-1);
        presentLast.ShouldBe(1);
        bothMissing.ShouldBe(0);
    }
}
