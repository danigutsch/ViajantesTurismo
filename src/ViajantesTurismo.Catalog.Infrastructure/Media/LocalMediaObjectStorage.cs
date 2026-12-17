using SharedKernel.ObjectStorage;
using SharedKernel.ObjectStorage.FileSystem;
using ViajantesTurismo.Catalog.Domain;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Maps Catalog's key, media type, and public address policy onto the shared filesystem object store.</summary>
internal static class LocalMediaObjectStorage
{
    private const string UriPathSeparator = "/";

    /// <summary>Creates the filesystem store for the configured media root and public address.</summary>
    /// <param name="options">The local media storage options.</param>
    /// <returns>The store.</returns>
    public static FileSystemObjectStore CreateStore(LocalMediaObjectStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new FileSystemObjectStore(new FileSystemObjectStoreOptions(
            options.RootPath,
            key => PublicAddress(options.PublicBaseUri, key),
            key => (GetContentType(key.Value), null))
        {
            MaxKeyLength = CatalogDomainLimits.MaxMediaObjectKeyLength,
            KeyAllowed = key => !key.Value.StartsWith("..", StringComparison.Ordinal),
            TemporaryFilePrefix = ".viajantes-",
        });
    }

    private static Uri PublicAddress(Uri baseAddress, ObjectStorageKey key)
    {
        var kind = baseAddress.IsAbsoluteUri ? UriKind.Absolute : UriKind.Relative;
        var baseUri = baseAddress.OriginalString.EndsWith(UriPathSeparator, StringComparison.Ordinal)
            ? baseAddress
            : new Uri(baseAddress.OriginalString + UriPathSeparator, kind);
        var escapedKey = key.ToEscapedPath();
        return baseUri.IsAbsoluteUri
            ? new Uri(baseUri, escapedKey)
            : new Uri(baseUri.OriginalString + escapedKey, UriKind.Relative);
    }

    private static string GetContentType(string objectKey) => Path.GetExtension(objectKey).ToUpperInvariant() switch
    {
        ".AVIF" => "image/avif",
        ".GIF" => "image/gif",
        ".ICO" => "image/x-icon",
        ".JPG" or ".JPEG" => "image/jpeg",
        ".PNG" => "image/png",
        ".WEBP" => "image/webp",
        _ => "application/octet-stream"
    };
}
