using SharedKernel.Testing;

namespace ViajantesTurismo.ArchitectureTests.Repository;

[TestFocus(TestFocus.DriftGuard)]
public sealed class ReleasePrepMigrationWorkflowTests
{
    private const string AssetRoot = "src/ViajantesTurismo.MigrationService";
    private const string VerifiedSql = "SELECT 1;\n";
    private const string SqlDigest = "b4e0497804e46e0a0b0b8c31975b062152d551bac49c3c2e80932567b4085dcd";
    private const string VerificationStep = "      - name: Verify governed migration SQL inventory and checksums\n";

    [Fact]
    public void Release_prep_selects_migration_changes_and_verifies_SQL_before_export()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "release-prep.yml"));

        // Act
        var pullRequest = workflow.Split("\n  workflow_dispatch:", StringSplitOptions.None)[0];
        var verificationIndex = workflow.IndexOf(VerificationStep, StringComparison.Ordinal);
        var exportIndex = workflow.IndexOf("      - name: Export Aspire resource model\n", StringComparison.Ordinal);

        // Assert
        pullRequest.ShouldContain($"\n      - {AssetRoot}/Baselines/PostgreSql/**\n", StringComparison.Ordinal);
        pullRequest.ShouldContain($"\n      - {AssetRoot}/Expansions/PostgreSql/**\n", StringComparison.Ordinal);
        verificationIndex.ShouldBeGreaterThan(-1);
        exportIndex.ShouldBeGreaterThan(verificationIndex);
    }

    [Theory]
    [InlineData("Baselines", VerifiedSql, false, null, 0)]
    [InlineData("Baselines", "SELECT 2;\n", false, null, 1)]
    [InlineData("Expansions", "SELECT 2;\n", false, null, 1)]
    [InlineData("Expansions", VerifiedSql, true, null, 1)]
    [InlineData("Baselines", VerifiedSql, false, "../outside.sql", 1)]
    public async Task Release_prep_requires_exact_governed_SQL_assets(
        string assetGroup, string sql, bool unlistedSql, string? extraManifestPath, int expected)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var workflow = await File.ReadAllTextAsync(
            Path.Combine(root, ".github", "workflows", "release-prep.yml"), cancellationToken);
        var steps = workflow.Split(VerificationStep, StringSplitOptions.None);
        steps.Length.ShouldBe(2);
        var verification = steps[1].Split("      - name:", StringSplitOptions.None)[0];
        var script = verification.Split("        run: |\n", StringSplitOptions.None)[1];
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile("verify.bash", script);
        foreach (var group in (string[])["Baselines", "Expansions"])
        {
            var directory = $"{AssetRoot}/{group}/PostgreSql";
            workspace.WriteFile($"{directory}/migration.sql", group == assetGroup ? sql : VerifiedSql);
            var manifest = $"{SqlDigest}  migration.sql\n";
            if (group == assetGroup && extraManifestPath is not null)
            {
                manifest += $"{SqlDigest}  {extraManifestPath}\n";
            }

            workspace.WriteFile($"{directory}/SHA256SUMS", manifest);
        }

        if (unlistedSql)
        {
            workspace.WriteFile($"{AssetRoot}/{assetGroup}/PostgreSql/unlisted.sql", VerifiedSql);
        }

        workspace.WriteFile($"{AssetRoot}/{assetGroup}/outside.sql", VerifiedSql);

        // Act
        var result = await TestProcess.Run("bash", workspace.RootPath,
            ["-e", "-o", "pipefail", "verify.bash"], cancellationToken);

        // Assert
        result.ExitCode.ShouldBe(expected);
    }
}
