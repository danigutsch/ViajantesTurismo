using System.Security.Cryptography;
using SharedKernel.Integrity;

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
    public bool TryBuildKeyRing(out HmacKeyRing? keyRing)
    {
        keyRing = null;
        if (string.IsNullOrWhiteSpace(KeyId) && string.IsNullOrWhiteSpace(Key) && VerificationKeys.Count == 0)
        {
            return true;
        }

        if (!TryCreateKey(KeyId, Key, out var current) || current is null)
        {
            return false;
        }

        var verificationOnly = new List<HmacSigningKey>(VerificationKeys.Count);
        foreach (var configured in VerificationKeys)
        {
            if (!TryCreateKey(configured?.KeyId, configured?.Key, out var key) || key is null)
            {
                return false;
            }

            verificationOnly.Add(key);
        }

        return HmacKeyRing.TryCreate(current, verificationOnly, out keyRing);
    }

    private static bool TryCreateKey(string? keyId, string? key, out HmacSigningKey? signingKey)
    {
        signingKey = null;
        if (key is null)
        {
            return false;
        }

        // WHY: Base64 of n characters decodes to at most three quarters of n bytes.
        var material = new byte[(key.Length * 3 / 4) + 3];
        try
        {
            return Convert.TryFromBase64String(key, material, out var written)
                && HmacSigningKey.TryCreate(keyId, material.AsSpan(0, written), out signingKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(material);
        }
    }
}
