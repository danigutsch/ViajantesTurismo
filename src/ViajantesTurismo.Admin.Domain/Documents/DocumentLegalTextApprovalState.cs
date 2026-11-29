namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Identifies whether the legal text of a contract template version may generate customer contracts.</summary>
public enum DocumentLegalTextApprovalState
{
    /// <summary>No approved text exists yet, such as text still awaiting counsel; it cannot generate contracts.</summary>
    NotApproved = 0,

    /// <summary>
    /// Placeholder text the owner allows for development and review. It generates contracts that are marked
    /// <c>Pending counsel review</c> and is not approved for production customer use.
    /// </summary>
    PlaceholderPendingCounselReview = 1,

    /// <summary>Text approved by counsel for customer use.</summary>
    CounselApproved = 2
}
