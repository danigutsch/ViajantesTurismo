using JetBrains.Annotations;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Represents medical information and allergies.
/// </summary>
public sealed class MedicalInfo
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MedicalInfo"/> class.
    /// </summary>
    /// <param name="allergies">The allergies.</param>
    /// <param name="additionalInfo">The additional medical information.</param>
    private MedicalInfo(string? allergies, string? additionalInfo)
    {
        Allergies = allergies;
        AdditionalInfo = additionalInfo;
    }

    /// <summary>
    /// DO NOT USE. This constructor is required by Entity Framework Core for materialization.
    /// </summary>
    [UsedImplicitly]
    private MedicalInfo()
    {
    }

    /// <summary>Allergies.</summary>
    public string? Allergies
    {
        get; private set;
    }

    /// <summary>Additional medical information.</summary>
    public string? AdditionalInfo
    {
        get; private set;
    }

    /// <summary>
    /// Creates a new instance of <see cref="MedicalInfo"/> with validation.
    /// </summary>
    /// <param name="allergies">The allergies.</param>
    /// <param name="additionalInfo">The additional medical information.</param>
    /// <returns>A <see cref="Result{MedicalInfo}"/> containing the medical info or validation errors.</returns>
    public static Result<MedicalInfo> Create(string? allergies, string? additionalInfo)
    {
        var errors = new ValidationErrors();
        var sanitizedAllergies = SanitizedText.Optional(errors, allergies, "Allergies", "Allergies", AdminDomainLimits.MaxMedicalInfoLength);
        var sanitizedAdditionalInfo = SanitizedText.Optional(errors, additionalInfo, "AdditionalInfo", "Additional information", AdminDomainLimits.MaxMedicalInfoLength);

        if (errors.HasErrors)
        {
            return errors.ToResult<MedicalInfo>();
        }

        return Result.Ok(new MedicalInfo(sanitizedAllergies, sanitizedAdditionalInfo));
    }
}
