namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Names how staff verified the identity of the person who made a request. The evidence itself is never stored.</summary>
public enum IdentityVerificationMethod
{
    /// <summary>The request was confirmed through contact details the company already held for the subject.</summary>
    KnownContactChannel = 0,

    /// <summary>Staff saw an identity document; only an opaque reference to the restricted record is kept.</summary>
    IdentityDocumentSighted = 1,

    /// <summary>A representative proved their authority to act for the subject.</summary>
    RepresentativeAuthority = 2,
}
