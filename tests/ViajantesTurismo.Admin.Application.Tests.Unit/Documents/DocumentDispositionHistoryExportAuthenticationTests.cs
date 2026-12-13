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
        export.FormatVersion.ShouldBe(2);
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
        var rotated = DocumentDispositionHistoryKeyRing.Create(
            DocumentDispositionExportTestData.OtherKey, [DocumentDispositionExportTestData.Key]).Value;
        var withoutEarlierKey = DocumentDispositionHistoryKeyRing.Create(DocumentDispositionExportTestData.OtherKey, []).Value;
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

    [Theory]
    [InlineData(null, 32)]
    [InlineData("", 32)]
    [InlineData("has space", 32)]
    [InlineData("slash/key", 32)]
    [InlineData("k", 31)]
    [InlineData("k", 0)]
    public void A_signing_key_needs_a_plain_identifier_and_at_least_32_bytes(string? keyId, int length)
    {
        // Act
        var result = DocumentDispositionHistorySigningKey.Create(keyId, new byte[length]);
        var tooLongId = DocumentDispositionHistorySigningKey.Create(new string('k', DocumentDispositionHistorySigningKey.MaxKeyIdLength + 1), new byte[32]);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        tooLongId.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_signing_key_never_states_its_material_and_a_key_ring_refuses_a_repeated_identifier()
    {
        // Arrange
        var material = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
        var key = DocumentDispositionHistorySigningKey.Create("key.2026-11_a", material).Value;
        var sameId = DocumentDispositionExportTestData.CreateKey("key.2026-11_a", 9);

        // Act
        var text = key.ToString();
        var repeated = DocumentDispositionHistoryKeyRing.Create(key, [sameId]);
        var ring = DocumentDispositionHistoryKeyRing.Create(key, [DocumentDispositionExportTestData.OtherKey]).Value;

        // Assert
        text.ShouldBe("DocumentDispositionHistorySigningKey key.2026-11_a [redacted]");
        text.ShouldNotContain(Convert.ToBase64String(material), StringComparison.Ordinal);
        text.ShouldNotContain(Convert.ToHexStringLower(material), StringComparison.Ordinal);
        repeated.Status.ShouldBe(ResultStatus.Invalid);
        ring.Current.ShouldBe(key);
        ring.Find("key.2026-11_a").ShouldBe(key);
        ring.Find(DocumentDispositionExportTestData.OtherKey.KeyId).ShouldBe(DocumentDispositionExportTestData.OtherKey);
        ring.Find("unknown").ShouldBeNull();
        ring.Find(null).ShouldBeNull();
    }
}
