namespace ViajantesTurismo.AppHost.Tests.Architecture;

/// <summary>A checked-in file of this repository that a guard test reads.</summary>
/// <param name="FullPath">The absolute path of the file.</param>
internal sealed record RepositoryFile(string FullPath)
{
    /// <summary>Names the file at the given path segments below the repository root.</summary>
    public static RepositoryFile At(params string[] segments) =>
        new(Path.Combine([RepositoryRoot.Locate("ViajantesTurismo.slnx"), .. segments]));

    /// <summary>Names a GitHub Actions workflow of this repository.</summary>
    public static RepositoryFile Workflow(string name) => At(".github", "workflows", name);

    /// <summary>Reads the file.</summary>
    public string Read() => File.ReadAllText(FullPath);

    /// <summary>Reads the file within the current test's cancellation.</summary>
    public async Task<string> ReadText() => await File.ReadAllTextAsync(FullPath, TestContext.Current.CancellationToken);
}
