using System.Xml.Linq;
using SharedKernel.Testing;

namespace ViajantesTurismo.ArchitectureTests.Repository;

/// <summary>
/// Aspire restores and builds the stacks' projects again inside the isolated Podman child. This guard keeps that restore
/// a no-op.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class IsolatedChildRestoreInputTests
{
    [Fact]
    public async Task Restore_uses_the_same_package_folder_with_or_without_a_trailing_separator()
    {
        // Arrange
        using var workspace = new TemporaryWorkspace();
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
            new XElement("Import", new XAttribute("Project", Path.Combine(root, "Directory.Build.props"))));
        workspace.WriteFile("RestoreProbe.csproj", project.ToString());
        var packages = Path.Combine(workspace.RootPath, "packages");

        // Act
        var withoutSeparator = await RestoreProbe.PackagesPath(workspace, packages);
        var withSeparator = await RestoreProbe.PackagesPath(workspace, packages + Path.DirectorySeparatorChar);
        var unset = await RestoreProbe.PackagesPath(workspace, null);

        // Assert
        withoutSeparator.ShouldBe(packages + Path.DirectorySeparatorChar);
        withSeparator.ShouldBe(withoutSeparator);
        unset.ShouldBeEmpty();
    }
}
