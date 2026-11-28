using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Closes a data-subject request case without fulfilment, with an opaque reason code.</summary>
public sealed record RejectSubjectRequestDto
{
    /// <summary>Gets the opaque reason code.</summary>
    [Required]
    [StringLength(ContractConstants.MaxSubjectRequestCodeLength)]
    [RegularExpression(ContractConstants.SubjectRequestCodePattern)]
    public required string ReasonCode
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "RejectSubjectRequestDto [redacted]";
}
