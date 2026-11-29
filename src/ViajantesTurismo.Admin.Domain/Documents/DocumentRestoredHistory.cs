namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>What a restored database already holds of the disposition history.</summary>
/// <param name="PresentEntryIds">The authoritative entry identifiers that the restore already contains.</param>
/// <param name="NewestEntryAt">The occurrence time of the restore's newest entry, or null when it has none.</param>
/// <param name="UnknownEntryCount">How many of the restore's entries since the snapshot start the authoritative copy lacks.</param>
/// <param name="Watermark">The restore's latest watermark, or null.</param>
public sealed record DocumentRestoredHistory(
    IReadOnlySet<Guid> PresentEntryIds,
    DateTimeOffset? NewestEntryAt,
    int UnknownEntryCount,
    DocumentDispositionWatermark? Watermark);
