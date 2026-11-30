using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// The keys a deployment configured for disposition history exports: one that signs new exports and verifies, and any
/// number that only verify, so a deployment can change its key and still replay files signed with the previous one.
/// </summary>
public sealed class DocumentDispositionHistoryKeyRing
{
    private readonly Dictionary<string, DocumentDispositionHistorySigningKey> keys;

    private DocumentDispositionHistoryKeyRing(
        DocumentDispositionHistorySigningKey current, Dictionary<string, DocumentDispositionHistorySigningKey> keys)
    {
        Current = current;
        this.keys = keys;
    }

    /// <summary>Gets the key that signs new exports.</summary>
    public DocumentDispositionHistorySigningKey Current
    {
        get;
    }

    /// <summary>Creates the ring. Every key identifier must be distinct.</summary>
    /// <param name="current">The key that signs new exports.</param>
    /// <param name="verificationOnly">Keys that only verify exports signed earlier.</param>
    /// <returns>The ring, or a validation failure for a repeated identifier.</returns>
    public static Result<DocumentDispositionHistoryKeyRing> Create(
        DocumentDispositionHistorySigningKey current, IEnumerable<DocumentDispositionHistorySigningKey> verificationOnly)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(verificationOnly);

        var keys = new Dictionary<string, DocumentDispositionHistorySigningKey>(StringComparer.Ordinal)
        {
            [current.KeyId] = current,
        };
        foreach (var key in verificationOnly)
        {
            if (key is null || !keys.TryAdd(key.KeyId, key))
            {
                return DocumentDispositionHistoryErrors.InvalidSigningKey().ConvertError<DocumentDispositionHistoryKeyRing>();
            }
        }

        return Result.Ok(new DocumentDispositionHistoryKeyRing(current, keys));
    }

    /// <summary>Returns the key an export names, or null when the deployment does not hold it.</summary>
    /// <param name="keyId">The key identifier an export states.</param>
    /// <returns>The key, or null.</returns>
    public DocumentDispositionHistorySigningKey? Find(string? keyId) => keyId is not null && keys.TryGetValue(keyId, out var key) ? key : null;
}
