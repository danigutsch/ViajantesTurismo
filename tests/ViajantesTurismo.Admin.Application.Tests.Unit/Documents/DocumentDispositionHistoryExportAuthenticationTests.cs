using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionHistoryExportAuthenticationTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExportedAt = BackupPoint.AddHours(3);
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public void An_export_names_its_key_and_carries_a_tag_that_depends_on_the_key_and_on_the_content()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var changed = DocumentDispositionExportTestData.Rehash(export with
        {
            Entries = [export.Entries[0] with { TargetId = Guid.CreateVersion7() }, .. export.Entries.Skip(1)],
        });

        // Act
        var sameKey = export.ComputeAuthenticationTag(DocumentDispositionExportTestData.Key);
        var otherKey = export.ComputeAuthenticationTag(DocumentDispositionExportTestData.OtherKey);
        var otherContent = changed.ComputeAuthenticationTag(DocumentDispositionExportTestData.Key);

        // Assert
        export.FormatVersion.ShouldBe(3);
        export.KeyId.ShouldBe(DocumentDispositionExportTestData.Key.KeyId);
        var tag = export.AuthenticationTag.ShouldNotBeNull();
        tag.Length.ShouldBe(DocumentDispositionHistoryExport.AuthenticationTagLength);
        tag.ShouldBe(sameKey);
        tag.ShouldNotBe(otherKey);
        tag.ShouldNotBe(otherContent);
        tag.ShouldNotBe(export.ContentSha256);
    }

    [Fact]
    public void Opening_refuses_content_changed_by_someone_without_the_key_even_when_the_hash_was_restated()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var expected = DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>();
        var forgedEntry = DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), LineageId, BackupPoint.AddMinutes(2)).Value.ToExport();

        // Act
        var alteredEntry = DocumentDispositionExportTestData.Rehash(export with
        {
            Entries = [export.Entries[0] with { TargetId = Guid.CreateVersion7() }, .. export.Entries.Skip(1)],
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var addedEntry = DocumentDispositionExportTestData.Rehash(export with
        {
            Entries = [.. export.Entries, forgedEntry],
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var removedEntry = DocumentDispositionExportTestData.Rehash(export with
        {
            Entries = [.. export.Entries.Skip(1)],
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var alteredWatermark = DocumentDispositionExportTestData.Rehash(export with
        {
            Watermark = export.Watermark with
            {
                CompleteThrough = export.Watermark.CompleteThrough.AddMinutes(-1)
            },
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var alteredStart = DocumentDispositionExportTestData.Rehash(export with
        {
            Since = export.Since.AddMinutes(-1),
        }).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        alteredEntry.ShouldBe(expected);
        addedEntry.ShouldBe(expected);
        removedEntry.ShouldBe(expected);
        alteredWatermark.ShouldBe(expected);
        alteredStart.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("zz00000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("00")]
    public void Opening_refuses_a_missing_malformed_or_wrong_tag(string? tag)
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId) with
        {
            AuthenticationTag = tag,
        };

        // Act
        var result = export.Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>());
    }

    [Fact]
    public void Opening_refuses_an_uppercase_restatement_of_the_right_tag()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var tag = export.AuthenticationTag.ShouldNotBeNull();
        var uppercase = export with
        {
            AuthenticationTag = tag.ToUpperInvariant(),
        };

        // Act
        var result = uppercase.Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>());
    }

    [Fact]
    public void Opening_refuses_a_missing_or_unknown_key_identifier_and_a_tag_made_under_another_key()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var signedWithOtherKey = DocumentDispositionHistoryExport.From(
            DocumentDispositionTestData.Snapshot(BackupPoint, DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1))),
            ExportedAt,
            DocumentDispositionExportTestData.OtherKey).Value;
        var relabelled = signedWithOtherKey with
        {
            KeyId = DocumentDispositionExportTestData.Key.KeyId,
        };
        var withoutKeyId = export with
        {
            KeyId = null,
        };

        // Act
        var unknownKey = signedWithOtherKey.Open(DocumentDispositionExportTestData.KeyRing);
        var wrongKey = relabelled.Open(DocumentDispositionExportTestData.KeyRing);
        var missingKeyId = withoutKeyId.Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        unknownKey.ShouldBe(DocumentDispositionHistoryErrors.ExportSigningKeyUnknown().ConvertError<DocumentDispositionHistorySnapshot>());
        wrongKey.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>());
        missingKeyId.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>());
    }

    [Fact]
    public void A_rotated_deployment_signs_with_the_new_key_and_still_opens_exports_signed_with_a_listed_earlier_key()
    {
        // Arrange
        var earlier = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var rotated = DocumentDispositionExportTestData.Ring(
            DocumentDispositionExportTestData.OtherKey, DocumentDispositionExportTestData.Key);
        var withoutEarlierKey = DocumentDispositionExportTestData.Ring(DocumentDispositionExportTestData.OtherKey);
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));

        // Act
        var newExport = DocumentDispositionHistoryExport.From(snapshot, ExportedAt, rotated.Current).Value;
        var openedEarlier = earlier.Open(rotated);
        var openedNew = newExport.Open(rotated);
        var afterRemoval = earlier.Open(withoutEarlierKey);

        // Assert
        newExport.KeyId.ShouldBe(DocumentDispositionExportTestData.OtherKey.KeyId);
        openedEarlier.IsSuccess.ShouldBeTrue();
        openedNew.IsSuccess.ShouldBeTrue();
        afterRemoval.ShouldBe(DocumentDispositionHistoryErrors.ExportSigningKeyUnknown().ConvertError<DocumentDispositionHistorySnapshot>());
    }

    [Fact]
    public void Opening_refuses_the_unsigned_first_format_version()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId) with
        {
            FormatVersion = 1,
        };

        // Act
        var result = DocumentDispositionExportTestData.Resign(export).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportFormatUnsupported().ConvertError<DocumentDispositionHistorySnapshot>());
    }
}
