using SharedKernel.Integrity;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// The content of a disposition history export file: the history up to a recorded completeness watermark, with the format
/// it is written in, its entry count and a hash of its content. A deployment keeps the file outside the database backup so
/// the history survives a restore. The hash detects damage. The authentication tag, an HMAC-SHA-256 under a key the
/// deployment holds outside the database, proves the file was written by a holder of that key and not changed since.
/// </summary>
/// <param name="Format">The format name, <see cref="FormatName" />.</param>
/// <param name="FormatVersion">The format version, <see cref="CurrentFormatVersion" />.</param>
/// <param name="ExportedAt">When the export was produced, in UTC.</param>
/// <param name="Since">The earliest occurrence instant the export includes, in UTC.</param>
/// <param name="Watermark">The completeness watermark that bounds the export.</param>
/// <param name="EntryCount">The number of entries.</param>
/// <param name="ContentSha256">The lowercase hexadecimal SHA-256 digest of the canonical content.</param>
/// <param name="Entries">The entries from <paramref name="Since" /> to the watermark, in replay order.</param>
public sealed record DocumentDispositionHistoryExport(
    string Format,
    int FormatVersion,
    DateTimeOffset ExportedAt,
    DateTimeOffset Since,
    DocumentDispositionWatermarkExport Watermark,
    int EntryCount,
    string ContentSha256,
    IReadOnlyList<DocumentDispositionEntryExport> Entries)
{
    /// <summary>The name every export states, so another file is recognized and refused.</summary>
    public const string FormatName = "viajantes-turismo.document-disposition-history";

    /// <summary>The format version this application writes and reads.</summary>
    public const int CurrentFormatVersion = 3;

    /// <summary>The length of the lowercase hexadecimal authentication tag.</summary>
    public const int AuthenticationTagLength = 64;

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

    /// <summary>
    /// Exports the entries of <paramref name="snapshot" /> that its watermark covers. History without a watermark is not
    /// exported, because a replay could not prove it complete.
    /// </summary>
    /// <param name="snapshot">The history read from the database of record.</param>
    /// <param name="exportedAt">The export instant, in UTC.</param>
    /// <param name="signingKey">The key that signs the export.</param>
    /// <returns>The export, or the conflict that stops it.</returns>
    public static Result<DocumentDispositionHistoryExport> From(
        DocumentDispositionHistorySnapshot snapshot, DateTimeOffset exportedAt, HmacSigningKey signingKey)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(signingKey);

        if (snapshot.Watermark is not { } watermark)
        {
            return DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<DocumentDispositionHistoryExport>();
        }

        var covered = snapshot.Entries
            .Where(entry => watermark.Covers(entry.OccurredAt))
            .Order(DocumentDispositionEntry.ReplayOrder)
            .Select(entry => entry.ToExport())
            .ToArray();
        if (covered.Length > DocumentDispositionLimits.MaxExportEntries)
        {
            return DocumentDispositionHistoryErrors.ExportTooLarge().ConvertError<DocumentDispositionHistoryExport>();
        }

        var export = new DocumentDispositionHistoryExport(
            FormatName, CurrentFormatVersion, exportedAt, snapshot.Since, watermark.ToExport(), covered.Length, string.Empty, covered);
        var hashed = export with
        {
            ContentSha256 = export.ComputeContentSha256(),
            KeyId = signingKey.KeyId,
        };
        return Result.Ok(hashed with
        {
            AuthenticationTag = hashed.ComputeAuthenticationTag(signingKey),
        });
    }

    /// <summary>
    /// Checks the file and returns the history it holds, with the recorded identifiers of its entries and watermark. It
    /// refuses another format or version, content that does not match the stated count and hash, a file whose tag does not
    /// verify under a configured key, and entries this
    /// application could not have recorded.
    /// </summary>
    /// <param name="keyRing">The keys the deployment configured.</param>
    /// <returns>The history, or the validation failure that refuses the file.</returns>
    public Result<DocumentDispositionHistorySnapshot> Open(HmacKeyRing keyRing)
    {
        ArgumentNullException.ThrowIfNull(keyRing);

        if (!string.Equals(Format, FormatName, StringComparison.Ordinal) || FormatVersion != CurrentFormatVersion)
        {
            return DocumentDispositionHistoryErrors.ExportFormatUnsupported().ConvertError<DocumentDispositionHistorySnapshot>();
        }

        if (Entries.Count > DocumentDispositionLimits.MaxExportEntries ||
            EntryCount != Entries.Count ||
            !string.Equals(ContentSha256, ComputeContentSha256(), StringComparison.Ordinal))
        {
            return DocumentDispositionHistoryErrors.ExportIntegrityFailed().ConvertError<DocumentDispositionHistorySnapshot>();
        }

        if (KeyId is null || AuthenticationTag is null)
        {
            return DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>();
        }

        if (keyRing.Find(KeyId) is not { } signingKey)
        {
            return DocumentDispositionHistoryErrors.ExportSigningKeyUnknown().ConvertError<DocumentDispositionHistorySnapshot>();
        }

        if (!HasAuthenticationTag(signingKey))
        {
            return DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>();
        }

        if (Since.Offset != TimeSpan.Zero || ExportedAt.Offset != TimeSpan.Zero)
        {
            return Inconsistent();
        }

        var readWatermark = DocumentDispositionWatermark.FromExport(Watermark);
        if (readWatermark.IsFailure)
        {
            return readWatermark.ConvertError<DocumentDispositionWatermark, DocumentDispositionHistorySnapshot>();
        }

        var watermark = readWatermark.Value;
        if (watermark.RecordedAt > ExportedAt)
        {
            return Inconsistent();
        }

        var entries = new List<DocumentDispositionEntry>(Entries.Count);
        var seen = new HashSet<Guid>();
        foreach (var exported in Entries)
        {
            var read = DocumentDispositionEntry.FromExport(exported);
            if (read.IsFailure)
            {
                return read.ConvertError<DocumentDispositionEntry, DocumentDispositionHistorySnapshot>();
            }

            var entry = read.Value;
            if (!seen.Add(entry.Id) || entry.OccurredAt < Since || !watermark.Covers(entry.OccurredAt))
            {
                return Inconsistent();
            }

            entries.Add(entry);
        }

        return Result.Ok(new DocumentDispositionHistorySnapshot(Since, entries, watermark));
    }

    /// <summary>
    /// Computes the content hash: SHA-256 over every field in a fixed order, each one framed by <see cref="FramedHash" /> so
    /// no field can move a boundary and an absent field differs from an empty one. The order is the format name, the
    /// version, the export instant, the start, the watermark (identifier, completeness point, recorder, recording instant),
    /// the number of entries, then each entry in file order: identifier, kind, target, lineage, occurrence instant, hold
    /// basis, purpose code, authority reference, actor, reason code, effective instant, review instant, expiry instant,
    /// idempotency scope, idempotency key, release request, active staff count, artifact digest, subject customer, subject
    /// request kind and verification method. Identifiers use the hyphenated form and instants the round-trip form.
    /// </summary>
    /// <returns>The lowercase hexadecimal digest.</returns>
    public string ComputeContentSha256()
    {
        using var hash = FramedHash.Sha256();
        return AppendContent(hash).FinishHex();
    }

    /// <summary>
    /// Computes the authentication tag: HMAC-SHA-256 under <paramref name="signingKey" /> over the key identifier followed by
    /// the same field sequence as <see cref="ComputeContentSha256" />, which includes the format name, the version, the
    /// watermark and the number of entries. The tag is the lowercase hexadecimal digest.
    /// </summary>
    /// <param name="signingKey">The key to compute the tag under.</param>
    /// <returns>The lowercase hexadecimal tag.</returns>
    public string ComputeAuthenticationTag(HmacSigningKey signingKey)
    {
        ArgumentNullException.ThrowIfNull(signingKey);

        using var authenticator = FramedHash.HmacSha256(signingKey);
        return AppendContent(authenticator.Append(signingKey.KeyId)).FinishHex();
    }

    private bool HasAuthenticationTag(HmacSigningKey signingKey)
    {
        if (AuthenticationTag is not { Length: AuthenticationTagLength } stated)
        {
            return false;
        }

        using var authenticator = FramedHash.HmacSha256(signingKey);
        return AppendContent(authenticator.Append(signingKey.KeyId)).MatchesHex(stated);
    }

    private FramedHash AppendContent(FramedHash hash)
    {
        hash.Append(Format)
            .Append(FormatVersion)
            .Append(ExportedAt)
            .Append(Since)
            .Append(Watermark.Id)
            .Append(Watermark.CompleteThrough)
            .Append(Watermark.RecordedBy)
            .Append(Watermark.RecordedAt)
            .Append(Entries.Count);
        foreach (var entry in Entries)
        {
            hash.Append(entry.Id)
                .Append(entry.Kind)
                .Append(entry.TargetId)
                .Append(entry.DocumentLineageId)
                .Append(entry.OccurredAt)
                .Append(entry.HoldBasis)
                .Append(entry.PurposeCode)
                .Append(entry.AuthorityReference)
                .Append(entry.ActorId)
                .Append(entry.ReasonCode)
                .Append(entry.EffectiveFrom)
                .Append(entry.ReviewDueAt)
                .Append(entry.ExpiresAt)
                .Append(entry.IdempotencyScope)
                .Append(entry.IdempotencyKey)
                .Append(entry.ReleaseRequestId)
                .Append(entry.ActiveStaffCount)
                .Append(entry.ContentSha256)
                .Append(entry.SubjectCustomerId)
                .Append(entry.SubjectRequestKind)
                .Append(entry.VerificationMethod);
        }

        return hash;
    }

    private static Result<DocumentDispositionHistorySnapshot> Inconsistent() =>
        DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionHistorySnapshot>();
}
