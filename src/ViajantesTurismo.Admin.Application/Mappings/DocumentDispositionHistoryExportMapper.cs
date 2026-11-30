using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps a disposition history export between its domain content and the file contract, field by field.</summary>
public static class DocumentDispositionHistoryExportMapper
{
    /// <summary>Maps a recorded watermark to its read contract.</summary>
    public static GetDocumentDispositionWatermarkDto MapToWatermarkDto(DocumentDispositionWatermarkExport watermark)
    {
        ArgumentNullException.ThrowIfNull(watermark);

        return new GetDocumentDispositionWatermarkDto
        {
            Id = watermark.Id,
            CompleteThrough = watermark.CompleteThrough,
            RecordedBy = watermark.RecordedBy,
            RecordedAt = watermark.RecordedAt,
        };
    }

    /// <summary>Maps an export to the file contract.</summary>
    public static DocumentDispositionHistoryExportDto MapToDto(DocumentDispositionHistoryExport export)
    {
        ArgumentNullException.ThrowIfNull(export);

        return new DocumentDispositionHistoryExportDto
        {
            Format = export.Format,
            FormatVersion = export.FormatVersion,
            ExportedAt = export.ExportedAt,
            Since = export.Since,
            Watermark = MapToWatermarkDto(export.Watermark),
            EntryCount = export.EntryCount,
            ContentSha256 = export.ContentSha256,
            KeyId = export.KeyId,
            AuthenticationTag = export.AuthenticationTag,
            Entries = [.. export.Entries.Select(MapToDto)],
        };
    }

    /// <summary>
    /// Maps a received file to export content without judging it; <see cref="DocumentDispositionHistoryExport.Open" /> does
    /// that. A file that lacks its watermark, its entry list or one of the listed entries has no content to map.
    /// </summary>
    /// <returns>The content, or null when a part of the file is missing.</returns>
    public static DocumentDispositionHistoryExport? MapToExport(DocumentDispositionHistoryExportDto file)
    {
        ArgumentNullException.ThrowIfNull(file);

        IReadOnlyList<DocumentDispositionEntryDto?>? entries = file.Entries;
        if (file.Watermark is not { } watermark || entries is null || entries.Any(entry => entry is null))
        {
            return null;
        }

        return new DocumentDispositionHistoryExport(
            file.Format,
            file.FormatVersion,
            file.ExportedAt,
            file.Since,
            new DocumentDispositionWatermarkExport(watermark.Id, watermark.CompleteThrough, watermark.RecordedBy, watermark.RecordedAt),
            file.EntryCount,
            file.ContentSha256,
            [.. file.Entries.Select(MapToExport)])
        {
            KeyId = file.KeyId,
            AuthenticationTag = file.AuthenticationTag,
        };
    }

    private static DocumentDispositionEntryDto MapToDto(DocumentDispositionEntryExport entry) => new()
    {
        Id = entry.Id,
        Kind = entry.Kind,
        TargetId = entry.TargetId,
        DocumentLineageId = entry.DocumentLineageId,
        OccurredAt = entry.OccurredAt,
        HoldBasis = entry.HoldBasis,
        PurposeCode = entry.PurposeCode,
        AuthorityReference = entry.AuthorityReference,
        ActorId = entry.ActorId,
        ReasonCode = entry.ReasonCode,
        EffectiveFrom = entry.EffectiveFrom,
        ReviewDueAt = entry.ReviewDueAt,
        ExpiresAt = entry.ExpiresAt,
        IdempotencyScope = entry.IdempotencyScope,
        IdempotencyKey = entry.IdempotencyKey,
        ReleaseRequestId = entry.ReleaseRequestId,
        ActiveStaffCount = entry.ActiveStaffCount,
        ContentSha256 = entry.ContentSha256,
        SubjectCustomerId = entry.SubjectCustomerId,
        SubjectRequestKind = entry.SubjectRequestKind,
        VerificationMethod = entry.VerificationMethod,
    };

    private static DocumentDispositionEntryExport MapToExport(DocumentDispositionEntryDto entry) =>
        new(entry.Id, entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.OccurredAt)
        {
            HoldBasis = entry.HoldBasis,
            PurposeCode = entry.PurposeCode,
            AuthorityReference = entry.AuthorityReference,
            ActorId = entry.ActorId,
            ReasonCode = entry.ReasonCode,
            EffectiveFrom = entry.EffectiveFrom,
            ReviewDueAt = entry.ReviewDueAt,
            ExpiresAt = entry.ExpiresAt,
            IdempotencyScope = entry.IdempotencyScope,
            IdempotencyKey = entry.IdempotencyKey,
            ReleaseRequestId = entry.ReleaseRequestId,
            ActiveStaffCount = entry.ActiveStaffCount,
            ContentSha256 = entry.ContentSha256,
            SubjectCustomerId = entry.SubjectCustomerId,
            SubjectRequestKind = entry.SubjectRequestKind,
            VerificationMethod = entry.VerificationMethod,
        };
}
