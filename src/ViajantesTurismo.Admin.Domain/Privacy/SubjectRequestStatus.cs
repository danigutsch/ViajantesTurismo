namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Tracks where a data-subject request case stands.</summary>
public enum SubjectRequestStatus
{
    /// <summary>The case is open and the requester's identity is not verified yet.</summary>
    AwaitingVerification = 0,

    /// <summary>The requester's identity is verified and the request can be fulfilled.</summary>
    Verified = 1,

    /// <summary>An erasure was requested and waits for a different active staff member to approve it.</summary>
    AwaitingErasureApproval = 2,

    /// <summary>The request was fulfilled.</summary>
    Completed = 3,

    /// <summary>The erasure was approved but refused under a retention exception, such as a disposition hold.</summary>
    Refused = 4,

    /// <summary>The case was closed without fulfilment, for example because the identity could not be verified.</summary>
    Rejected = 5,
}
