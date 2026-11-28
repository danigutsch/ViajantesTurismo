using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Records how staff verified the requester's identity. Evidence stays in the restricted record; only its opaque reference is sent.</summary>
public sealed record VerifySubjectIdentityDto
{
    /// <summary>Gets the method: <c>KnownContactChannel</c>, <c>IdentityDocumentSighted</c> or <c>RepresentativeAuthority</c>.</summary>
    [Required]
    [AllowedValues(
        ContractConstants.SubjectVerificationKnownContactChannel,
        ContractConstants.SubjectVerificationIdentityDocumentSighted,
        ContractConstants.SubjectVerificationRepresentativeAuthority)]
    public required string Method
    {
        get; init;
    }

    /// <summary>Gets the opaque reference to the restricted verification evidence.</summary>
    [Required]
    [StringLength(ContractConstants.MaxSubjectRequestCodeLength)]
    [RegularExpression(ContractConstants.SubjectRequestCodePattern)]
    public required string VerificationReference
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "VerifySubjectIdentityDto [redacted]";
}
