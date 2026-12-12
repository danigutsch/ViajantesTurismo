using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// Opens a data-subject request case for an Admin customer. The case reference is an opaque code that points to the
/// restricted record holding the request itself; it never carries names, e-mail addresses or free text.
/// </summary>
public sealed record CreateSubjectRequestDto
{
    /// <summary>Gets the identifier that the caller chose for the case. A repeat with the same identifier opens no second case.</summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the requested right: <c>Access</c> or <c>Erasure</c>.</summary>
    [Required]
    [AllowedValues(ContractConstants.SubjectRequestKindAccess, ContractConstants.SubjectRequestKindErasure)]
    public required string Kind
    {
        get; init;
    }

    /// <summary>Gets the Admin customer the request is about.</summary>
    public required Guid SubjectCustomerId
    {
        get; init;
    }

    /// <summary>Gets the opaque reference to the restricted case record.</summary>
    [Required]
    [StringLength(ContractConstants.MaxSubjectRequestCodeLength)]
    [RegularExpression(ContractConstants.SubjectRequestCodePattern)]
    public required string CaseReference
    {
        get; init;
    }

    /// <summary>Gets when the company received the request; it cannot be in the future.</summary>
    public required DateTimeOffset ReceivedAt
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "CreateSubjectRequestDto [redacted]";
}
