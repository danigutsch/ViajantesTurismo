namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Identifies an auditable document operation.</summary>
public enum DocumentAuditOperation
{
    /// <summary>A customer-facing document draft was requested.</summary>
    Generate = 0,

    /// <summary>A document was read.</summary>
    Read = 1,

    /// <summary>Staff review was started.</summary>
    BeginReview = 2,

    /// <summary>Changes were requested.</summary>
    RequestChanges = 3,

    /// <summary>An editable field was updated.</summary>
    UpdateField = 4,

    /// <summary>A document was approved.</summary>
    Approve = 5,

    /// <summary>A document artifact was finalized.</summary>
    Finalize = 6,

    /// <summary>A replacement document revision was requested.</summary>
    Regenerate = 7,

    /// <summary>A document was voided.</summary>
    Void = 8,

    /// <summary>A finalized artifact was downloaded.</summary>
    Download = 9,

    /// <summary>A disposition hold was placed on a document lineage.</summary>
    PlaceHold = 10,

    /// <summary>A disposition hold on a document lineage was released.</summary>
    ReleaseHold = 11,

    /// <summary>A reviewer acknowledged that the source or template changed since the replaced revision.</summary>
    AcknowledgeChanges = 12,

    /// <summary>A staff member requested the release of a hold, which stays in effect until approved.</summary>
    ProposeHoldRelease = 13,

    /// <summary>A pending hold release request was withdrawn; the hold stays in effect.</summary>
    WithdrawHoldRelease = 14,

    /// <summary>The disposition history was exported to a file up to its completeness watermark.</summary>
    ExportDispositionHistory = 15,

    /// <summary>A disposition history export was replayed into a restored database.</summary>
    ReplayDispositionHistory = 16,

    /// <summary>A finalized revision was superseded by the finalization of a newer one.</summary>
    Supersede = 17
}
