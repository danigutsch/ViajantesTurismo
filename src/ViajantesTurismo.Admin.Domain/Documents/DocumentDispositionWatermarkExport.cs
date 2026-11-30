namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>A completeness watermark as an export file states it.</summary>
/// <param name="Id">The recorded watermark identifier.</param>
/// <param name="CompleteThrough">The instant up to which the exported history is complete, in UTC.</param>
/// <param name="RecordedBy">The opaque identifier of whoever recorded the watermark.</param>
/// <param name="RecordedAt">When the watermark was recorded, in UTC.</param>
public sealed record DocumentDispositionWatermarkExport(Guid Id, DateTimeOffset CompleteThrough, string RecordedBy, DateTimeOffset RecordedAt);
