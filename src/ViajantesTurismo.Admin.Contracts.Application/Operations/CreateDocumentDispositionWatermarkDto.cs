using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// Records that the disposition history is verified complete up to a settled point. The recorder comes from the
/// authenticated principal and is not part of the request.
/// </summary>
public sealed record CreateDocumentDispositionWatermarkDto
{
    /// <summary>Gets the UTC instant up to which every entry is known to be held; it must be at least the settling period in the past.</summary>
    [Required]
    public required DateTimeOffset CompleteThrough
    {
        get; init;
    }
}
