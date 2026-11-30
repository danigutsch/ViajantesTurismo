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

    /// <summary>Rejects an authoritative snapshot that starts too late to include every entry the restore may lack.</summary>
    /// <returns>A validation failure.</returns>
    public static Result SnapshotStartsTooLate() => Result.Invalid(
        detail: "The authoritative snapshot must start at least the settling period before the backup point and before the restore's newest entry.",
        field: "since",
        message: "The history snapshot starts too late.");

    /// <summary>Refuses a replay whose restored state contradicts a history entry, such as a released hold that is absent.</summary>
    /// <returns>A conflict.</returns>
    public static Result ReplayInconsistent() =>
        Result.Conflict(detail: "The restored database contradicts the authoritative disposition history, for example it lacks a hold that the history releases.");
}
