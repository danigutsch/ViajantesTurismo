using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class CiRestoreWarningTests
{
    [Fact]
    public void Build_job_fails_on_blocking_restore_advisories_before_its_other_checks()
    {
        // Arrange
        var workflow = RepositoryFile.Workflow("ci.yml").Read();
        var script = RepositoryFile.At(".github", "ci", "post-build.sh").Read();

        // Act
        var verify = script.IndexOf("dotnet ci verify-restore-warnings --log TestResults/restore.log", StringComparison.Ordinal);
        var locks = script.IndexOf("dotnet release verify-lock-coverage", StringComparison.Ordinal);

        // Assert
        workflow.ShouldContain("post-build-script: .github/ci/post-build.sh", StringComparison.Ordinal);
        script.ShouldContain("set -euo pipefail", StringComparison.Ordinal);
        verify.ShouldBeGreaterThan(-1);
        locks.ShouldBeGreaterThan(verify);
        script.ShouldContain("--exceptions .github/ci-warning-exceptions.json", StringComparison.Ordinal);
        script.ShouldNotContain("|| true", StringComparison.Ordinal);
    }
}
