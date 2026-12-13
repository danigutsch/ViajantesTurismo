using System.Text.Json;
using System.Xml.Linq;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>
/// Aspire restores and builds the stacks' projects again inside the isolated Podman child. These guards keep that restore
/// a no-op and keep the child's builds from leaving build servers behind.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class IsolatedChildRestoreInputTests
{
    private static readonly string[] BuildServerSettings =
        ["env", "UseSharedCompilation=false", "MSBUILDDISABLENODEREUSE=1", "DOTNET_CLI_USE_MSBUILD_SERVER=false"];

    public static TheoryData<string> PodmanRecipes =>
        [".config/consumer-verification-podman.json", ".config/consumer-verification-podman-budget.json"];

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

    [Theory]
    [MemberData(nameof(PodmanRecipes))]
    public async Task Podman_recipe_turns_off_build_servers_for_OpenApi_generation_and_each_isolated_child(string recipe)
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, recipe), TestContext.Current.CancellationToken));

        // Act
        var steps = document.RootElement.EnumerateArray()
            .Select(static step => step.EnumerateArray().Select(static item => item.ValueKind == JsonValueKind.String ? item.ToString() : "<input>").ToArray())
            .ToArray();
        var openApi = steps.Where(static step => step.Contains("openapi", StringComparer.Ordinal)).ShouldHaveSingleItem();
        var children = steps.Where(static step => step.Contains("run-isolated-podman", StringComparer.Ordinal))
            .Select(static step => step[(Array.IndexOf(step, "--") + 1)..])
            .ToArray();

        // Assert
        openApi.ShouldBe([.. BuildServerSettings, "dotnet", "ci", "openapi", "generate"]);
        children.Length.ShouldBe(2);
        children.ShouldAllSatisfy(static child => child[..BuildServerSettings.Length].ShouldBe(BuildServerSettings));
    }
}
