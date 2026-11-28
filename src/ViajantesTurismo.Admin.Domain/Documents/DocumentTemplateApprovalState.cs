namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Identifies where a registered document template version is in its approval lifecycle.</summary>
public enum DocumentTemplateApprovalState
{
    /// <summary>The version is being prepared and cannot generate documents.</summary>
    Draft = 0,

    /// <summary>The version is approved; the highest approved version of a template generates new drafts.</summary>
    Approved = 1,

    /// <summary>The version was replaced or withdrawn; existing documents keep it, but it generates nothing new.</summary>
    Retired = 2
}
