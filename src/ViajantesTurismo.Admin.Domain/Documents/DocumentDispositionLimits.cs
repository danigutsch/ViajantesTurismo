namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Bounds the persisted document disposition history and its completeness watermark.</summary>
public static class DocumentDispositionLimits
{
    /// <summary>The maximum length of an opaque actor, purpose, authority or reason code in a history entry.</summary>
    public const int MaxCodeLength = 128;

    /// <summary>The maximum length of a hold basis name in a history entry.</summary>
    public const int MaxBasisLength = 48;

    /// <summary>The maximum length of the stored disposition kind name.</summary>
    public const int MaxKindLength = 32;

    /// <summary>The maximum length of the stored scope of a purged idempotency entry, matching the idempotency store.</summary>
    public const int MaxIdempotencyScopeLength = 200;

    /// <summary>The maximum length of the stored key of a purged idempotency entry, matching the idempotency store.</summary>
    public const int MaxIdempotencyKeyLength = 255;

    /// <summary>The length of the hexadecimal SHA-256 digest of a finalized artifact in a history entry.</summary>
    public const int ContentSha256Length = 64;

    /// <summary>
    /// The most entries one history export may hold, so the file stays within the upload limit of a replay. A longer period
    /// is exported from a later start.
    /// </summary>
    public const int MaxExportEntries = 10_000;

    /// <summary>
    /// How long a history entry may take to commit after it occurred. A watermark may only claim completeness up to this
    /// long before it is recorded, and a replay reads history from this long before the backup point.
    /// </summary>
    public static readonly TimeSpan WatermarkSettlingPeriod = TimeSpan.FromMinutes(15);
}
