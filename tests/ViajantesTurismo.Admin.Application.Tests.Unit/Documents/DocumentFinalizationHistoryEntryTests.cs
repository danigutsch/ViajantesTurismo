using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentFinalizationHistoryEntryTests
{
    private const string Digest = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid RevisionId = Guid.CreateVersion7();
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public void RevisionFinalized_keeps_the_identifiers_the_digest_and_a_fixed_reason_code_only()
    {
        // Arrange
        var finalization = new DocumentFinalizationRecord(RevisionId, LineageId, Digest, Now);

        // Act
        var result = DocumentDispositionEntry.RevisionFinalized(finalization);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = result.Value;
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(RevisionId);
        entry.DocumentLineageId.ShouldBe(LineageId);
        entry.OccurredAt.ShouldBe(Now);
        entry.ContentSha256.ShouldBe(Digest);
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.ActorId.ShouldBeNull();
        entry.HoldBasis.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
        entry.AuthorityReference.ShouldBeNull();
        entry.IdempotencyScope.ShouldBeNull();
        entry.IdempotencyKey.ShouldBeNull();
        entry.ReleaseRequestId.ShouldBeNull();
        entry.ActiveStaffCount.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a0")]
    [InlineData("9F86D081884C7D659A2FEAA0C55AD015A3BF4F1B2B0B822CD15D6C15B0F00A08")]
    [InlineData("zf86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08")]
    public void RevisionFinalized_rejects_a_value_that_is_not_a_lowercase_hexadecimal_digest(string digest)
    {
        // Arrange
        var finalization = new DocumentFinalizationRecord(RevisionId, LineageId, digest, Now);

        // Act
        var result = DocumentDispositionEntry.RevisionFinalized(finalization);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
    }

    [Fact]
    public void RevisionFinalized_rejects_a_missing_revision_a_missing_lineage_and_a_time_that_is_not_UTC()
    {
        // Arrange
        var valid = new DocumentFinalizationRecord(RevisionId, LineageId, Digest, Now);

        // Act
        Result<DocumentDispositionEntry>[] results =
        [
            DocumentDispositionEntry.RevisionFinalized(valid with { RevisionId = Guid.Empty }),
            DocumentDispositionEntry.RevisionFinalized(valid with { DocumentLineageId = Guid.Empty }),
            DocumentDispositionEntry.RevisionFinalized(valid with { FinalizedAt = Now.ToOffset(TimeSpan.FromHours(1)) }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
        }
    }

    [Fact]
    public async Task ApplyTo_restores_the_recorded_finalization()
    {
        // Arrange
        var target = new RecordingDocumentReplayTarget { Outcome = DocumentReplayOutcome.RegenerationRequired };
        var finalization = new DocumentFinalizationRecord(RevisionId, LineageId, Digest, Now);
        var entry = DocumentDispositionEntry.RevisionFinalized(finalization).Value;

        // Act
        var outcome = await entry.ApplyTo(target, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        target.Calls.ShouldBe([$"restore-finalization {RevisionId:N} {Digest}"]);
        target.RestoredFinalization.ShouldBe(finalization);
    }
}
