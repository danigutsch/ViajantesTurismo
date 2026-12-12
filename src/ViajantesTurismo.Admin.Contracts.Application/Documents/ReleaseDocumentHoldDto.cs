using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// Releases a disposition hold. The reason is an opaque code, never free text. The releasing actor comes from the
/// authenticated principal and is not part of the request.
/// </summary>
public sealed record ReleaseDocumentHoldDto
{
    /// <summary>Gets the identifier the caller chose for the new release request. Sending it again is a conflict, never a second release request.</summary>
    [Required]
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the opaque reason code recorded with the release.</summary>
    [Required]
    [StringLength(ContractConstants.MaxDocumentHoldCodeLength)]
    [RegularExpression(ContractConstants.DocumentHoldCodePattern)]
    public required string ReasonCode
    {
        get; init;
    }
}
