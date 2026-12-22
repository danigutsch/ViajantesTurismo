namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Names the checked-in files of the AppHost project.</summary>
internal static class AppHostProjectFile
{
    /// <summary>Names a file in the AppHost project directory.</summary>
    public static RepositoryFile Named(string name) => RepositoryFile.At("src", "ViajantesTurismo.AppHost", name);
}
