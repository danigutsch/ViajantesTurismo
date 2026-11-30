namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>A completeness watermark of the disposition history: every entry at or before its point is held.</summary>
public sealed record GetDocumentDispositionWatermarkDto
{
    /// <summary>Gets the recorded watermark identifier.</summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the instant up to which the history is complete, in UTC.</summary>
    public required DateTimeOffset CompleteThrough
    {
        get; init;
    }

    /// <summary>Gets the opaque identifier of whoever recorded the watermark.</summary>
    public required string RecordedBy
    {
        get; init;
    }

    /// <summary>Gets when the watermark was recorded, in UTC.</summary>
    public required DateTimeOffset RecordedAt
    {
        get; init;
    }
}
