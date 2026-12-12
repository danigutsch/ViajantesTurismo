using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[TestFocus(TestFocus.DriftGuard)]
public sealed class ReleasePrepMigrationWorkflowTests
{
    private const string ScriptStep = "      - name: Generate idempotent migration scripts\n";

    [Fact]
    public void Release_prep_scripts_every_migration_owning_context_before_export()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "release-prep.yml"));
        var owners = Directory.GetFiles(Path.Combine(root, "src"), "*ModelSnapshot.cs", SearchOption.AllDirectories)
            .Select(path => (
                Project: Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)) ?? string.Empty),
                Context: Path.GetFileNameWithoutExtension(path)[..^"ModelSnapshot".Length]))
            .ToArray();

        // Act
        var pullRequest = workflow.Split("\n  workflow_dispatch:", StringSplitOptions.None)[0];
        var scriptIndex = workflow.IndexOf(ScriptStep, StringComparison.Ordinal);
        var exportIndex = workflow.IndexOf("      - name: Export Aspire resource model\n", StringComparison.Ordinal);
        var scriptStep = scriptIndex < 0 ? string.Empty : workflow[scriptIndex..exportIndex];

        // Assert
        owners.Length.ShouldBe(4);
        scriptIndex.ShouldBeGreaterThan(-1);
        exportIndex.ShouldBeGreaterThan(scriptIndex);
        scriptStep.ShouldContain("migrations script --idempotent", StringComparison.Ordinal);
        foreach (var (project, context) in owners)
        {
            pullRequest.ShouldContain($"\n      - src/{project}/Migrations/**\n", StringComparison.Ordinal);
            scriptStep.ShouldContain($"\n          {project} {context}\n", StringComparison.Ordinal);
        }
    }
}
