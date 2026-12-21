using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class SecurityWorkflowContractTests
{
    [Fact]
    public async Task Secret_scanning_calls_the_shared_workflow_pinned_to_the_candidate_library_revision()
    {
        // Arrange
        var file = RepositoryFile.Workflow("secret-scan.yml");
        var revision = SharedKernelCandidate.Revision();

        // Act
        var workflow = await file.ReadText();

        // Assert
        workflow.ShouldContain($"uses: danigutsch/PandaBear.SharedKernel/.github/workflows/secret-scan-reusable.yml@{revision}", StringComparison.Ordinal);
        workflow.ShouldContain($"source-ref: {revision}", StringComparison.Ordinal);
        workflow.ShouldContain("source-repository: danigutsch/PandaBear.SharedKernel", StringComparison.Ordinal);
        workflow.ShouldContain("runner: ${{ vars.CI_UBUNTU_RUNNER }}", StringComparison.Ordinal);
        workflow.ShouldContain("    permissions:\n      contents: read\n      security-events: write\n    uses:", StringComparison.Ordinal);
        workflow.ShouldNotContain("contents: write", StringComparison.Ordinal);
        workflow.ShouldNotContain("secrets:", StringComparison.Ordinal);
        workflow.ShouldNotContain("pull_request_target", StringComparison.Ordinal);
        workflow.ShouldContain("schedule:", StringComparison.Ordinal);
    }
}
