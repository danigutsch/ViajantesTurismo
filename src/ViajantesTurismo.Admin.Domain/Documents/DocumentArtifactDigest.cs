using System.Security.Cryptography;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Computes the digest that finalization records for the sealed bytes of a document revision.</summary>
public static class DocumentArtifactDigest
{
    /// <summary>Computes the canonical lowercase hexadecimal SHA-256 digest of the supplied bytes.</summary>
    /// <param name="content">The sealed bytes.</param>
    /// <returns>The digest.</returns>
    public static string ComputeSha256(ReadOnlySpan<byte> content)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(content, hash);
        return Convert.ToHexStringLower(hash);
    }
}
