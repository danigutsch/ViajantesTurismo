namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>What the scanner saw of one upload when the scan began.</summary>
/// <param name="Position">The position of the content stream.</param>
/// <param name="Length">The length that the caller announced.</param>
/// <param name="HasExpectedBytes">Whether the bytes read from the stream equal the expected photo.</param>
internal sealed record ScannedUpload(long Position, long Length, bool HasExpectedBytes);
