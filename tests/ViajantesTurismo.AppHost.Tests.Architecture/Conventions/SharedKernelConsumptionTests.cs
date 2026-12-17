using System.Xml.Linq;
using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

public static class SharedKernelConsumptionTests
{
    private static readonly string[] LockedFolders = ["src", "tests", "benchmarks", "scripts"];

    [Fact]
    public static void Application_consumes_shared_kernel_packages_without_owning_library_sources()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var solution = XDocument.Load(Path.Combine(root, "ViajantesTurismo.slnx"));

        // Act
        var sourceReferences = solution.Descendants("Project")
            .Select(project => project.Attribute("Path")?.Value)
            .OfType<string>()
            .SelectMany(path => XDocument.Load(Path.Combine(root, path)).Descendants("ProjectReference"))
            .Select(reference => reference.Attribute("Include")?.Value ?? string.Empty)
            .Where(reference => reference.Contains("SharedKernel", StringComparison.Ordinal))
            .ToArray();

        // Assert
        sourceReferences.ShouldBeEmpty();
        var libraryFolders = solution.Descendants("Folder")
            .Where(folder => ((string?)folder.Attribute("Name"))?.Contains("/SharedKernel", StringComparison.Ordinal) == true);
        libraryFolders.ShouldBeEmpty();
        Directory.Exists(Path.Combine(root, "src", "SharedKernel")).ShouldBeFalse();
        Directory.EnumerateDirectories(Path.Combine(root, "tests"), "SharedKernel.*").ShouldBeEmpty();
    }

    [Fact]
    public static void Application_build_configuration_does_not_own_library_packaging_rules()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var libraryRules = Directory.EnumerateFiles(Path.Combine(root, "src"), "Directory.Build.*", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("StartsWith('SharedKernel.')", StringComparison.Ordinal))
            .ToArray();

        // Assert
        libraryRules.ShouldBeEmpty();
    }

    [Fact]
    public static void All_project_locks_and_library_tools_resolve_the_pinned_candidate()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        using var pin = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".config", "sharedkernel-candidate.json")));
        var version = pin.RootElement.GetProperty("packageVersion").GetString();
        using var tools = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".config", "dotnet-tools.json")));

        // Act
        var lockPaths = LockedFolders
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "packages.lock.json", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToArray();

        // Assert
        lockPaths.ShouldNotBeEmpty();
        foreach (var lockPath in lockPaths)
        {
            using var packages = JsonDocument.Parse(File.ReadAllText(lockPath));
            foreach (var dependency in packages.RootElement.GetProperty("dependencies").EnumerateObject()
                .SelectMany(framework => framework.Value.EnumerateObject())
                .Where(dependency => dependency.Name.StartsWith("PandaBear.SharedKernel.", StringComparison.Ordinal)))
            {
                dependency.Value.GetProperty("resolved").GetString().ShouldBe(version);
            }
        }
        foreach (var tool in tools.RootElement.GetProperty("tools").EnumerateObject()
            .Where(tool => tool.Name.StartsWith("pandabear.sharedkernel.", StringComparison.OrdinalIgnoreCase)))
        {
            tool.Value.GetProperty("version").GetString().ShouldBe(version);
        }
    }

}
