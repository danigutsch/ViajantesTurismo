using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>
/// Decides whether a financial record may complete. With one active staff member the sole member approves alone and the
/// record is self-approved. With two or more, now or when the record was created, a different active member must take part,
/// either as the approver or as the
/// author of an accepted independent review of the current revision.
/// </summary>
public static class IndependentReview
{
    /// <summary>Returns whether the completion satisfies the staffing-aware independent review rule.</summary>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <param name="creatorId">The actor who created the record or revision.</param>
    /// <param name="approverId">The actor completing the record.</param>
    /// <param name="acceptedReviewerId">The author of the latest accepted review of the current revision, if any.</param>
    /// <param name="createdAt">The UTC instant the record or revision was created; the staffing at that instant also applies.</param>
    /// <returns><see langword="true" /> when the record may complete.</returns>
    public static bool IsSatisfied(ActiveStaff staffing, string creatorId, string approverId, string? acceptedReviewerId, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(staffing);

        return staffing.SatisfiesSecondPersonRule(creatorId, approverId, createdAt)
            || acceptedReviewerId is not null && staffing.SatisfiesSecondPersonRule(creatorId, acceptedReviewerId, createdAt);
    }

    /// <summary>Returns whether a stored completion is consistent with the active count it recorded.</summary>
    /// <param name="activeStaffCount">The recorded count, or <see langword="null" /> for a completion recorded before staffing.</param>
    /// <param name="creatorId">The record creator.</param>
    /// <param name="approverId">The recorded approver.</param>
    /// <param name="acceptedReviewerId">The author of an accepted review made before the completion, if any.</param>
    /// <returns><see langword="true" /> when the stored completion could have been accepted.</returns>
    internal static bool IsConsistent(int? activeStaffCount, string creatorId, string approverId, string? acceptedReviewerId) =>
        activeStaffCount switch
        {
            null => true,
            < 1 => false,
            1 => true,
            _ => !string.Equals(creatorId, approverId, StringComparison.Ordinal)
                || acceptedReviewerId is not null && !string.Equals(creatorId, acceptedReviewerId, StringComparison.Ordinal),
        };
}
