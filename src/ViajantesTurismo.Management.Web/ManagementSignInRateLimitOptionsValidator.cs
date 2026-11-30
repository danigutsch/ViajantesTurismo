using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Management.Web;

/// <summary>Validates <see cref="ManagementSignInRateLimitOptions" />, requiring a limit between one and the documented maximum.</summary>
internal sealed class ManagementSignInRateLimitOptionsValidator : IValidateOptions<ManagementSignInRateLimitOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, ManagementSignInRateLimitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.PermitsPerMinute is >= 1 and <= ManagementSignInRateLimitOptions.MaxPermitsPerMinute
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{ManagementSignInRateLimitOptions.SectionName}:{nameof(ManagementSignInRateLimitOptions.PermitsPerMinute)} must be between 1 and {ManagementSignInRateLimitOptions.MaxPermitsPerMinute}.");
    }
}
