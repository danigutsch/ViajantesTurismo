namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Names an audited change to a data-subject request case.</summary>
public enum SubjectRequestAction
{
    /// <summary>Staff opened the case.</summary>
    Opened = 0,

    /// <summary>Staff verified the requester's identity.</summary>
    IdentityVerified = 1,

    /// <summary>Staff closed the case without fulfilment.</summary>
    Rejected = 2,

    /// <summary>Staff delivered the access export.</summary>
    ExportDelivered = 3,

    /// <summary>Staff requested the erasure.</summary>
    ErasureRequested = 4,

    /// <summary>The erasure was approved and carried out.</summary>
    ErasureCompleted = 5,

    /// <summary>The erasure was approved and refused under a retention exception.</summary>
    ErasureRefused = 6,
}
