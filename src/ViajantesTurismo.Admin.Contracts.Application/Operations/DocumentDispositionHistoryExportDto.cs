namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// A disposition history export file: the history up to a recorded completeness watermark, with its format, entry count
/// content hash and authentication tag. Keep it outside the database backup; a replay after a restore takes it back unchanged.
/// </summary>
public sealed record DocumentDispositionHistoryExportDto
{
    /// <summary>Gets the format name.</summary>
    public required string Format
    {
        get; init;
    }

    /// <summary>Gets the format version.</summary>
    public required int FormatVersion
    {
        get; init;
    }

    /// <summary>Gets when the export was produced, in UTC.</summary>
    public required DateTimeOffset ExportedAt
    {
        get; init;
    }

    /// <summary>Gets the earliest occurrence instant the export includes, in UTC.</summary>
    public required DateTimeOffset Since
    {
        get; init;
    }

    /// <summary>Gets the completeness watermark that bounds the export.</summary>
    public required GetDocumentDispositionWatermarkDto Watermark
    {
        get; init;
    }

    /// <summary>Gets the number of entries.</summary>
    public required int EntryCount
    {
        get; init;
    }

    /// <summary>Gets the lowercase hexadecimal SHA-256 digest of the canonical content.</summary>
    public required string ContentSha256
    {
        get; init;
    }

    /// <summary>Gets the identifier of the key that signed the export. It names the key and is not secret.</summary>
    public string? KeyId
    {
        get; init;
    }

    /// <summary>Gets the lowercase hexadecimal HMAC-SHA-256 of the key identifier and the canonical content under that key.</summary>
    public string? AuthenticationTag
    {
        get; init;
    }

    /// <summary>Gets the entries from the start to the watermark, in replay order.</summary>
    public required IReadOnlyList<DocumentDispositionEntryDto> Entries
    {
        get; init;
    }
}
