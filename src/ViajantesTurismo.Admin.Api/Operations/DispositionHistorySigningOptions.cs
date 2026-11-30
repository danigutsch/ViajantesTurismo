using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>
/// The secret that signs disposition history exports and verifies them on replay. The deployment supplies it from its own
/// secret store; it is not kept in the Admin database, so a restore cannot roll it back and a database reader cannot forge
/// an export.
/// </summary>
internal sealed class DispositionHistorySigningOptions
{
    /// <summary>The configuration section the options bind from.</summary>
    public const string SectionName = "Documents:DispositionHistory:Signing";

    /// <summary>Gets or sets the identifier new exports record for the signing key. It is not secret.</summary>
    public string? KeyId
    {
        get; set;
    }

    /// <summary>Gets or sets the base64 key material of the signing key, at least 32 bytes. It is a secret.</summary>
    public string? Key
    {
        get; set;
    }

    /// <summary>Gets the keys that only verify exports signed earlier, so the signing key can be changed.</summary>
    public IList<DispositionHistoryVerificationKeyOptions> VerificationKeys { get; } = [];

    /// <summary>Returns the type name only, never the key material.</summary>
    public override string ToString() => $"{nameof(DispositionHistorySigningOptions)} [redacted]";

    /// <summary>
    /// Builds the key ring. No signing key and no verification key is "not configured": the result is true with no ring.
    /// Anything partial or malformed is false.
    /// </summary>
    /// <param name="keyRing">The key ring, or null when nothing is configured or the configuration is malformed.</param>
    /// <returns><see langword="false" /> when the configuration is malformed.</returns>
    public bool TryBuildKeyRing(out DocumentDispositionHistoryKeyRing? keyRing)
    {
        keyRing = null;
        if (string.IsNullOrWhiteSpace(KeyId) && string.IsNullOrWhiteSpace(Key) && VerificationKeys.Count == 0)
        {
            return true;
        }

        var current = CreateKey(KeyId, Key);
        if (current.IsFailure)
        {
            return false;
        }

        var verificationOnly = new List<DocumentDispositionHistorySigningKey>(VerificationKeys.Count);
        foreach (var configured in VerificationKeys)
        {
            var key = CreateKey(configured?.KeyId, configured?.Key);
            if (key.IsFailure)
            {
                return false;
            }

            verificationOnly.Add(key.Value);
        }

        var ring = DocumentDispositionHistoryKeyRing.Create(current.Value, verificationOnly);
        keyRing = ring.IsSuccess ? ring.Value : null;
        return ring.IsSuccess;
    }

    private static Result<DocumentDispositionHistorySigningKey> CreateKey(string? keyId, string? key)
    {
        // Base64 of n characters decodes to at most three quarters of n bytes.
        var material = new byte[((key?.Length ?? 0) * 3 / 4) + 3];
        return key is not null && Convert.TryFromBase64String(key, material, out var written)
            ? DocumentDispositionHistorySigningKey.Create(keyId, material.AsSpan(0, written))
            : DocumentDispositionHistoryErrors.InvalidSigningKey().ConvertError<DocumentDispositionHistorySigningKey>();
    }
}
