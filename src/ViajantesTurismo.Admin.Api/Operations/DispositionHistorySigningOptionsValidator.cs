using Microsoft.Extensions.Options;
using SharedKernel.OpenApi;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>
/// Fails startup when the disposition history signing keys are malformed, and outside Development when none is configured.
/// The failure names the configuration section and never a configured value.
/// </summary>
internal sealed class DispositionHistorySigningOptionsValidator(IHostEnvironment environment) : IValidateOptions<DispositionHistorySigningOptions>
{
    /// <summary>The failure for a deployment outside Development without a signing key.</summary>
    public const string MissingKeyMessage =
        $"{DispositionHistorySigningOptions.SectionName} requires KeyId and Key outside Development: disposition history exports must be signed.";

    /// <summary>The failure for malformed key configuration.</summary>
    public const string InvalidKeyMessage =
        $"{DispositionHistorySigningOptions.SectionName} needs distinct key identifiers of 1 to 64 letters, digits, dots, hyphens or underscores and base64 keys of at least 32 bytes.";

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DispositionHistorySigningOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.TryBuildKeyRing(out var keyRing))
        {
            return ValidateOptionsResult.Fail(InvalidKeyMessage);
        }

        // WHY: Build-time OpenAPI generation composes the host to read its routes and serves no request, so it needs no key.
        return keyRing is null && !environment.IsDevelopment() && !OpenApiGenerationMode.IsEnabled(environment)
            ? ValidateOptionsResult.Fail(MissingKeyMessage)
            : ValidateOptionsResult.Success;
    }
}
