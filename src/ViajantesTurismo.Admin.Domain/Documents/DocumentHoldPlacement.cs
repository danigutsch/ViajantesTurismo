namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The recorded fields of a disposition hold placement, enough to re-establish the same hold after a restore.</summary>
/// <param name="HoldId">The hold identifier.</param>
/// <param name="DocumentLineageId">The document lineage the hold restrains.</param>
/// <param name="Basis">The neutral hold basis name.</param>
/// <param name="PurposeCode">The opaque purpose code.</param>
/// <param name="AuthorityReference">The opaque reference to the authorizing record.</param>
/// <param name="PlacedBy">The opaque identifier of the placing actor.</param>
/// <param name="PlacedAt">When the hold was placed, in UTC.</param>
/// <param name="EffectiveFrom">When the hold takes effect, in UTC.</param>
/// <param name="ReviewDueAt">When the hold is due for review, in UTC.</param>
/// <param name="ExpiresAt">When the hold expires, in UTC, or null when it has no expiry.</param>
public sealed record DocumentHoldPlacement(
    Guid HoldId,
    Guid DocumentLineageId,
    string Basis,
    string PurposeCode,
    string AuthorityReference,
    string PlacedBy,
    DateTimeOffset PlacedAt,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset ReviewDueAt,
    DateTimeOffset? ExpiresAt);
