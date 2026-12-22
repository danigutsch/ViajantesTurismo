namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Identifies a stored document lineage with one finalized and one draft revision.</summary>
/// <param name="DocumentId">The lineage identifier that holds apply to.</param>
/// <param name="FinalizedId">The finalized revision.</param>
/// <param name="DraftId">The draft revision.</param>
internal sealed record SeededSubjectDocument(Guid DocumentId, Guid FinalizedId, Guid DraftId);
