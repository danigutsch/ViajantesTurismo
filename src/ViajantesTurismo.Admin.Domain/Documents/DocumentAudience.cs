namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Identifies the intended audience for a generated document.
/// </summary>
public enum DocumentAudience
{
    /// <summary>
    /// Customer-facing content.
    /// </summary>
    Customer = 0,

    /// <summary>
    /// Internal staff content.
    /// </summary>
    Staff = 1,

    /// <summary>
    /// Partner-facing content, such as for suppliers delivering tour services; it omits customer personal data.
    /// </summary>
    Partner = 2,

    /// <summary>
    /// Prospective clients being presented a tour; the content is public tour information.
    /// </summary>
    Prospect = 3
}
