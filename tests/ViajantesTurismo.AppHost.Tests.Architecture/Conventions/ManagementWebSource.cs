namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Locates the Management Web project and the third-party browser files it serves.
/// </summary>
internal static class ManagementWebSource
{
    /// <summary>Gets the Management Web project folder.</summary>
    public static string Folder() =>
        Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src", "ViajantesTurismo.Management.Web");

    /// <summary>Gets the folder of the <c>flag-icons</c> files that the site serves.</summary>
    public static string FlagIcons() => Path.Combine(Folder(), "wwwroot", "lib", "flag-icons");

    /// <summary>Gets the SHA-256 manifest of the files under <see cref="FlagIcons" />.</summary>
    public static string FlagIconsManifest() => Path.Combine(Folder(), "third-party", "flag-icons-7.0.0.sha256");
}
