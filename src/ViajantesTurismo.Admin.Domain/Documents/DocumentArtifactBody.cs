using System.Security.Cryptography;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Holds the sealed bytes for one document revision. Only finalizing a revision creates one.</summary>
public sealed class DocumentArtifactBody
{
    /// <summary>The length of the canonical hexadecimal SHA-256 digest.</summary>
    public const int Sha256HexLength = SHA256.HashSizeInBytes * 2;

    private byte[] _content = [];

    private DocumentArtifactBody()
    {
    }

    /// <summary>Seals an independent copy of the revision's artifact.</summary>
    /// <param name="documentId">The document revision identifier.</param>
    /// <param name="content">The finalized bytes.</param>
    internal DocumentArtifactBody(Guid documentId, ReadOnlySpan<byte> content)
    {
        DocumentId = documentId;
        _content = content.ToArray();
    }

    /// <summary>Gets the revision that sealed this artifact.</summary>
    public Guid DocumentId
    {
        get;
        private set;
    }

    /// <summary>Computes the canonical lowercase SHA-256 digest of the supplied bytes.</summary>
    public static string ComputeSha256(ReadOnlySpan<byte> content)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(content, hash);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>Returns an independent copy of the sealed bytes.</summary>
    internal ReadOnlyMemory<byte> CopyContent() => new((byte[])_content.Clone());
}
