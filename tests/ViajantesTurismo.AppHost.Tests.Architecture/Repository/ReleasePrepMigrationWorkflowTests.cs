using SharedKernel.Testing;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[TestFocus(TestFocus.DriftGuard)]
public sealed class ReleasePrepMigrationWorkflowTests
{
    private const string PublishStep = "      - name: Publish migration bundles and scripts\n";

    [Fact]
    public void Release_prep_publishes_the_bundle_and_script_of_every_migration_owning_context()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "release-prep.yml"));
        string[] migrations =
        [
            ResourceNames.AdminMigrations,
            ResourceNames.BrandingMigrations,
            ResourceNames.CatalogMigrations,
            ResourceNames.SecurityMigrations,
        ];
        var owners = Directory.GetFiles(Path.Combine(root, "src"), "*ModelSnapshot.cs", SearchOption.AllDirectories)
            .Select(static path => Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)) ?? string.Empty))
            .ToArray();

        // Act
        var pullRequest = workflow.Split("\n  workflow_dispatch:", StringSplitOptions.None)[0];
        var stepIndex = workflow.IndexOf(PublishStep, StringComparison.Ordinal);
        var step = stepIndex < 0 ? string.Empty : workflow[stepIndex..].Split("\n\n", StringSplitOptions.None)[0];

        // Assert
        owners.Length.ShouldBe(migrations.Length);
        step.ShouldContain("dotnet tool run aspire -- publish", StringComparison.Ordinal);
        step.ShouldContain($"for migrations in {string.Join(' ', migrations)}; do", StringComparison.Ordinal);
        foreach (var project in owners)
        {
            pullRequest.ShouldContain($"\n      - src/{project}/Migrations/**\n", StringComparison.Ordinal);
        }
    }
}
