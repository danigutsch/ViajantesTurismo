using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps disposition holds to Admin-safe read DTOs that carry opaque codes and dates only.</summary>
public static class DocumentHoldMapper
{
    /// <summary>Maps a hold without a pending release request to its Admin read projection as seen at <paramref name="now" />.</summary>
    public static GetDocumentHoldDto MapToGetDocumentHoldDto(Hold hold, DateTimeOffset now) => MapToGetDocumentHoldDto(hold, now, null);

    /// <summary>Maps a hold and its pending release request, if any, to its Admin read projection as seen at <paramref name="now" />.</summary>
    public static GetDocumentHoldDto MapToGetDocumentHoldDto(Hold hold, DateTimeOffset now, DocumentHoldReleaseRequest? pendingRelease)
    {
        ArgumentNullException.ThrowIfNull(hold);

        return new GetDocumentHoldDto
        {
            Id = hold.Id,
            Basis = hold.Basis.ToString(),
            PurposeCode = hold.PurposeCode,
            AuthorityReference = hold.AuthorityReference,
            PlacedBy = hold.PlacedBy,
            PlacedAt = hold.PlacedAt,
            EffectiveFrom = hold.EffectiveFrom,
            ReviewDueAt = hold.ReviewDueAt,
            ExpiresAt = hold.ExpiresAt,
            ReleasedBy = hold.ReleasedBy,
            ReleasedAt = hold.ReleasedAt,
            ReleaseReasonCode = hold.ReleaseReasonCode,
            IsRestraining = hold.RestrainsAt(now),
            PendingRelease = pendingRelease is { IsPending: true } pending && pending.HoldId == hold.Id
                ? new GetDocumentHoldReleaseRequestDto
                {
                    ProposedBy = pending.ProposedBy,
                    ProposedAt = pending.ProposedAt,
                    ReasonCode = pending.ReasonCode,
                    ActiveStaffCount = pending.RequestActiveStaffCount,
                }
                : null,
        };
    }
}
