using System.Security.Cryptography;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// A secret the deployment holds and the database does not, with the identifier an export file records for it. It
/// authenticates disposition history exports, so a file written or changed by someone without the secret is refused. The
/// key material never leaves this type and is never part of its text.
/// </summary>
public sealed class DocumentDispositionHistorySigningKey
{
    /// <summary>The fewest bytes of key material, the output size of HMAC-SHA-256.</summary>
    public const int MinKeyBytes = 32;

    /// <summary>The most characters of a key identifier.</summary>
    public const int MaxKeyIdLength = 64;

    private readonly byte[] material;

    private DocumentDispositionHistorySigningKey(string keyId, byte[] material)
    {
        KeyId = keyId;
        this.material = material;
    }

    /// <summary>Gets the identifier an export records to name this key. It is not secret.</summary>
    public string KeyId
    {
        get;
    }

    /// <summary>Creates a key from its identifier and its secret material.</summary>
    /// <param name="keyId">One to 64 ASCII letters, digits, dots, hyphens or underscores.</param>
    /// <param name="material">At least 32 bytes; they are copied.</param>
    /// <returns>The key, or a validation failure that states neither value.</returns>
    public static Result<DocumentDispositionHistorySigningKey> Create(string? keyId, ReadOnlySpan<byte> material)
    {
        if (keyId is not { Length: > 0 and <= MaxKeyIdLength } || !keyId.All(IsKeyIdCharacter) || material.Length < MinKeyBytes)
        {
            return DocumentDispositionHistoryErrors.InvalidSigningKey().ConvertError<DocumentDispositionHistorySigningKey>();
        }

        return Result.Ok(new DocumentDispositionHistorySigningKey(keyId, material.ToArray()));
    }

    /// <summary>Returns the type name and the key identifier, never the key material.</summary>
    public override string ToString() => $"{nameof(DocumentDispositionHistorySigningKey)} {KeyId} [redacted]";

    /// <summary>Starts an HMAC-SHA-256 computation under this key; the caller disposes it.</summary>
    internal IncrementalHash CreateAuthenticator() => IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, material);

    private static bool IsKeyIdCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_';
}
