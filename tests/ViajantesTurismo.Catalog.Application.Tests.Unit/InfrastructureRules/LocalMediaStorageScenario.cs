using SharedKernel.ObjectStorage.FileSystem;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Owns a local media store rooted in a temporary directory and removes the directory when disposed.</summary>
internal sealed class LocalMediaStorageScenario : IDisposable
{
    private readonly TemporaryDirectory _directory;

    private LocalMediaStorageScenario(TemporaryDirectory directory, FileSystemObjectStore store)
    {
        _directory = directory;
        Store = store;
    }

    /// <summary>Gets the store under test.</summary>
    public FileSystemObjectStore Store
    {
        get;
    }

    /// <summary>Creates an empty store that publishes its objects under the given base address.</summary>
    /// <param name="publicBaseUri">The base address of the published objects.</param>
    public static LocalMediaStorageScenario PublishedAt(Uri publicBaseUri)
    {
        var directory = new TemporaryDirectory();
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions
        {
            RootPath = directory.Path,
            PublicBaseUri = publicBaseUri
        });
        return new LocalMediaStorageScenario(directory, store);
    }

    /// <summary>Creates an empty store.</summary>
    public static LocalMediaStorageScenario Empty()
    {
        var directory = new TemporaryDirectory();
        var store = LocalMediaObjectStorage.CreateStore(new LocalMediaObjectStorageOptions { RootPath = directory.Path });
        return new LocalMediaStorageScenario(directory, store);
    }

    /// <summary>Creates a store whose root holds one two-byte object with the given file name.</summary>
    /// <param name="fileName">The file name of the stored object.</param>
    /// <param name="ct">The cancellation token.</param>
    public static async Task<LocalMediaStorageScenario> WithObject(string fileName, CancellationToken ct)
    {
        var scenario = Empty();
        await File.WriteAllBytesAsync(Path.Combine(scenario._directory.Path, fileName), [1, 2], ct);
        return scenario;
    }

    /// <inheritdoc />
    public void Dispose() => _directory.Dispose();
}
