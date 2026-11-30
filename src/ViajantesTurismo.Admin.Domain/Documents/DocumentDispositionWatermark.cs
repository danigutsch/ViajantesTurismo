using JetBrains.Annotations;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// An append-only claim that the authoritative document disposition history holds every entry that occurred at or before
/// <see cref="CompleteThrough" />. A restore replay refuses to run when no watermark covers its backup point.
/// </summary>
public sealed class DocumentDispositionWatermark : IEntity<Guid>
{
    private DocumentDispositionWatermark(DateTimeOffset completeThrough, string recordedBy, DateTimeOffset recordedAt)
    {
        Id = Guid.CreateVersion7();
        CompleteThrough = completeThrough;
        RecordedBy = recordedBy;
        RecordedAt = recordedAt;
    }

    /// <summary>DO NOT USE. Required by Entity Framework Core for materialization.</summary>
    [UsedImplicitly]
    private DocumentDispositionWatermark()
    {
    }

    /// <summary>Gets the opaque watermark identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the instant up to which the history is complete, in UTC.</summary>
    public DateTimeOffset CompleteThrough
    {
        get; private init;
    }

    /// <summary>Gets the opaque identifier of whoever verified and recorded the watermark.</summary>
    public string RecordedBy { get; private init; } = default!;

    /// <summary>Gets when the watermark was recorded, in UTC.</summary>
    public DateTimeOffset RecordedAt
    {
        get; private init;
    }

    /// <summary>
    /// Records a new watermark. The point must be settled, at least <see cref="DocumentDispositionLimits.WatermarkSettlingPeriod" />
    /// before <paramref name="recordedAt" />, so no entry that occurred before it can still be uncommitted, and it must not
    /// move before <paramref name="previous" />.
    /// </summary>
    /// <param name="completeThrough">The instant up to which the history is complete.</param>
    /// <param name="previous">The latest recorded watermark, if any.</param>
    /// <param name="recordedBy">The opaque recorder identifier.</param>
    /// <param name="recordedAt">The recording instant, in UTC.</param>
    /// <returns>The watermark, a validation failure or a regression conflict.</returns>
    public static Result<DocumentDispositionWatermark> Advance(
        DateTimeOffset completeThrough,
        DocumentDispositionWatermark? previous,
        string recordedBy,
        DateTimeOffset recordedAt)
    {
        if (string.IsNullOrWhiteSpace(recordedBy) || recordedBy.Length > DocumentDispositionLimits.MaxCodeLength)
        {
            return DocumentDispositionHistoryErrors.InvalidRecorder().ConvertError<DocumentDispositionWatermark>();
        }

        if (completeThrough.Offset != TimeSpan.Zero ||
            recordedAt.Offset != TimeSpan.Zero ||
            completeThrough > recordedAt - DocumentDispositionLimits.WatermarkSettlingPeriod)
        {
            return DocumentDispositionHistoryErrors.WatermarkNotSettled().ConvertError<DocumentDispositionWatermark>();
        }

        if (previous is not null && completeThrough < previous.CompleteThrough)
        {
            return DocumentDispositionHistoryErrors.WatermarkRegressed().ConvertError<DocumentDispositionWatermark>();
        }

        return Result.Ok(new DocumentDispositionWatermark(completeThrough, recordedBy, recordedAt));
    }

    /// <summary>States the watermark as an export file carries it.</summary>
    /// <returns>The exported watermark.</returns>
    public DocumentDispositionWatermarkExport ToExport() => new(Id, CompleteThrough, RecordedBy, RecordedAt);

    /// <summary>
    /// Reads an exported watermark back with its recorded identifier. It must have been settled when it was recorded, as
    /// <see cref="Advance" /> required of it.
    /// </summary>
    /// <param name="exported">The watermark as the file states it.</param>
    /// <returns>The watermark, or a validation failure.</returns>
    public static Result<DocumentDispositionWatermark> FromExport(DocumentDispositionWatermarkExport exported)
    {
        ArgumentNullException.ThrowIfNull(exported);

        if (exported.Id == Guid.Empty)
        {
            return DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionWatermark>();
        }

        var settled = Advance(exported.CompleteThrough, null, exported.RecordedBy, exported.RecordedAt);
        return settled.IsFailure
            ? settled
            : Result.Ok(new DocumentDispositionWatermark(exported.CompleteThrough, exported.RecordedBy, exported.RecordedAt) { Id = exported.Id });
    }

    /// <summary>Returns whether the history is known complete at <paramref name="instant" />.</summary>
    /// <param name="instant">The instant to check.</param>
    /// <returns><see langword="true" /> when the instant is at or before <see cref="CompleteThrough" />.</returns>
    public bool Covers(DateTimeOffset instant) => instant <= CompleteThrough;

    /// <summary>Returns whether this watermark claims more completeness than <paramref name="other" />.</summary>
    /// <param name="other">Another watermark, or null.</param>
    /// <returns><see langword="true" /> when <paramref name="other" /> is absent or ends earlier.</returns>
    public bool Supersedes(DocumentDispositionWatermark? other) => other is null || CompleteThrough > other.CompleteThrough;
}
