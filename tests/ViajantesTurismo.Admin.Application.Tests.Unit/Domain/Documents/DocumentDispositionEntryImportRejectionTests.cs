using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Documents;

/// <summary>Protects the import of exported disposition entries: an entry that lacks what its kind must state is refused.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionEntryImportRejectionTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("HoldPlaced", null, null, null)]
    [InlineData("HoldReleaseProposed", null, null, null)]
    [InlineData("HoldReleaseWithdrawn", null, null, null)]
    [InlineData("IdempotencyEntryPurged", null, null, null)]
    [InlineData("RevisionFinalized", null, null, null)]
    [InlineData("RevisionVoided", null, null, null)]
    [InlineData("RevisionVoided", null, null, "NotAVoidReason")]
    [InlineData("SubjectRequestOpened", null, null, null)]
    [InlineData("SubjectRequestOpened", "Access", null, null)]
    [InlineData("SubjectRequestOpened", "access", null, null)]
    [InlineData("SubjectIdentityVerified", "Access", "Telepathy", null)]
    [InlineData("SubjectErasureRefused", "Erasure", null, "NotARefusalReason")]
    [InlineData("99", null, null, null)]
    [InlineData("0", null, null, null)]
    [InlineData("holdplaced", null, null, null)]
    public void An_exported_entry_that_lacks_what_its_kind_must_state_is_refused(string kind, string? subjectRequestKind, string? verificationMethod, string? reasonCode)
    {
        // Arrange
        var exported = new DocumentDispositionEntryExport(Guid.CreateVersion7(), kind, Guid.CreateVersion7(), null, At)
        {
            SubjectRequestKind = subjectRequestKind,
            VerificationMethod = verificationMethod,
            ReasonCode = reasonCode,
        };

        // Act
        var result = DocumentDispositionEntry.FromExport(exported);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void An_exported_entry_that_states_everything_its_kind_carries_is_read_back_with_its_recorded_identifier()
    {
        // Arrange
        var recorded = DocumentDispositionEntry.CustomerAnonymized(Guid.CreateVersion7(), At).Value;
        var exported = recorded.ToExport();

        // Act
        var result = DocumentDispositionEntry.FromExport(exported);
        var withAnExtraField = DocumentDispositionEntry.FromExport(exported with
        {
            PurposeCode = "purpose-1",
        });

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(exported.Id);
        result.Value.ToExport().ShouldBe(exported);
        withAnExtraField.Status.ShouldBe(ResultStatus.Invalid);
    }
}
