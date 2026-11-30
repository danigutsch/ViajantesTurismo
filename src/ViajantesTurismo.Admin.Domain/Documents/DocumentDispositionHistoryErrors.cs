using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Creates expected disposition history, watermark and restore replay failures. Messages never echo a submitted value.</summary>
public static class DocumentDispositionHistoryErrors
{
    /// <summary>Rejects a history entry with an empty identifier, a blank or oversized code, or a time that is not UTC.</summary>
    /// <returns>A validation failure.</returns>
    public static Result InvalidEntry() => Result.Invalid(
        detail: "A disposition history entry needs non-empty identifiers, bounded opaque codes and UTC times.",
        field: "dispositionEntry",
        message: "The disposition history entry is invalid.");

    /// <summary>Rejects a watermark point that is not UTC or is still inside the settling period.</summary>
    /// <returns>A validation failure.</returns>
    public static Result WatermarkNotSettled() => Result.Invalid(
        detail: "A completeness watermark must be a UTC instant at least the settling period before it is recorded.",
        field: "completeThrough",
        message: "The completeness point is not settled.");

    /// <summary>Rejects a watermark recorder that is blank or oversized.</summary>
    /// <returns>A validation failure.</returns>
    public static Result InvalidRecorder() => Result.Invalid(
        detail: "A completeness watermark needs an opaque recorder identifier.",
        field: "recordedBy",
        message: "The recorder identifier is invalid.");

    /// <summary>Rejects a watermark that would move completeness backwards.</summary>
    /// <returns>A conflict.</returns>
    public static Result WatermarkRegressed() =>
        Result.Conflict(detail: "A completeness watermark cannot move before the latest recorded watermark.");

    /// <summary>Refuses a replay whose authoritative history carries no completeness watermark.</summary>
    /// <returns>A conflict.</returns>
    public static Result WatermarkMissing() =>
        Result.Conflict(detail: "The authoritative disposition history has no completeness watermark, so a replay cannot prove it is complete.");

    /// <summary>Refuses a replay whose authoritative history is not known complete up to the backup point.</summary>
    /// <returns>A conflict.</returns>
    public static Result WatermarkDoesNotCoverBackupPoint() =>
        Result.Conflict(detail: "The completeness watermark ends before the backup point, so later dispositions may be missing.");

    /// <summary>Refuses a replay into a restore that holds history the authoritative copy lacks, so that copy is not complete.</summary>
    /// <returns>A conflict.</returns>
    public static Result RestoredHistoryUnknownToAuthority() =>
        Result.Conflict(detail: "The restored database holds disposition history that the authoritative copy lacks.");

    /// <summary>Refuses a replay of history that ends before the completeness point the restored database already records.</summary>
    /// <returns>A conflict.</returns>
    public static Result AuthoritativeHistoryOlderThanRestore() =>
        Result.Conflict(detail: "The disposition history ends before the completeness watermark the database already holds; use a later export.");

    /// <summary>Refuses an export that would hold more entries than one file may carry.</summary>
    /// <returns>A conflict.</returns>
    public static Result ExportTooLarge() =>
        Result.Conflict(detail: "The disposition history since the requested start exceeds the entries one export may hold; export from a later start.");

    /// <summary>Rejects an export file whose format name or version this application does not read.</summary>
    /// <returns>A validation failure.</returns>
    public static Result ExportFormatUnsupported() => Result.Invalid(
        detail: "The file is not a disposition history export in a format version this application reads.",
        field: "formatVersion",
        message: "The export format is not supported.");

    /// <summary>Rejects an export file whose content no longer matches its stated entry count or content hash.</summary>
    /// <returns>A validation failure.</returns>
    public static Result ExportIntegrityFailed() => Result.Invalid(
        detail: "The disposition history export does not match its stated entry count and content hash.",
        field: "contentSha256",
        message: "The export failed its integrity check.");

    /// <summary>Rejects signing key configuration with a malformed or repeated identifier or fewer than 32 bytes of key material.</summary>
    /// <returns>A validation failure.</returns>
    public static Result InvalidSigningKey() => Result.Invalid(
        detail: "A disposition history signing key needs a distinct identifier of 1 to 64 letters, digits, dots, hyphens or underscores and at least 32 bytes of key material.",
        field: "signingKey",
        message: "The signing key is invalid.");

    /// <summary>Refuses an export or a replay when the deployment configured no signing key.</summary>
    /// <returns>A conflict.</returns>
    public static Result SigningKeyNotConfigured() =>
        Result.Conflict(detail: "No disposition history signing key is configured, so an export cannot be signed or verified.");

    /// <summary>Rejects an export file signed with a key this deployment does not hold.</summary>
    /// <returns>A validation failure.</returns>
    public static Result ExportSigningKeyUnknown() => Result.Invalid(
        detail: "The disposition history export names a signing key that is not configured.",
        field: "keyId",
        message: "The signing key of the export is unknown.");

    /// <summary>Rejects an export file without an authentication tag, or whose tag does not verify under the key it names.</summary>
    /// <returns>A validation failure.</returns>
    public static Result ExportAuthenticationFailed() => Result.Invalid(
        detail: "The disposition history export carries no authentication tag that verifies under its signing key.",
        field: "authenticationTag",
        message: "The export failed its authentication check.");

    /// <summary>
    /// Rejects an export file whose parts contradict each other: a watermark without an identifier or recorded after the
    /// export, times that are not UTC, a repeated entry, or an entry outside the exported period.
    /// </summary>
    /// <returns>A validation failure.</returns>
    public static Result ExportInconsistent() => Result.Invalid(
        detail: "A disposition history export needs UTC times, an identified watermark recorded before the export, and distinct entries inside the exported period.",
        field: "entries",
        message: "The export is inconsistent.");

    /// <summary>Rejects an authoritative snapshot that starts too late to include every entry the restore may lack.</summary>
    /// <returns>A validation failure.</returns>
    public static Result SnapshotStartsTooLate() => Result.Invalid(
        detail: "The authoritative snapshot must start at least the settling period before the backup point and before the restore's newest entry.",
        field: "since",
        message: "The history snapshot starts too late.");

    /// <summary>Rejects an export request whose start is not a UTC instant.</summary>
    /// <returns>A validation failure.</returns>
    public static Result SnapshotStartNotUtc() => Result.Invalid(
        detail: "The start of a disposition history export must be a UTC instant.",
        field: "since",
        message: "The export start is not UTC.");

    /// <summary>Refuses a replay whose restored state contradicts a history entry, such as a released hold that is absent.</summary>
    /// <returns>A conflict.</returns>
    public static Result ReplayInconsistent() =>
        Result.Conflict(detail: "The restored database contradicts the authoritative disposition history, for example it lacks a hold that the history releases.");
}
