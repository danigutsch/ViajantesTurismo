using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class SharedKernelConsumerWorkflowTests
{
    [Fact]
    public void Lint_stages_the_pinned_candidate_and_restores_tools_before_running_checks()
    {
        // Arrange
        var file = RepositoryFile.Workflow("ci.yml");
        var workflow = file.Read();

        // Act
        var lintJob = workflow.Split("  lint:", StringSplitOptions.None)[1];
        var bootstrapPosition = lintJob.IndexOf("uses: danigutsch/PandaBear.SharedKernel/.github/actions/stage-candidate@", StringComparison.Ordinal);
        var restorePosition = lintJob.IndexOf("run: dotnet tool restore", StringComparison.Ordinal);
        var lintPosition = lintJob.IndexOf("dotnet repo verify-text-encoding", StringComparison.Ordinal);

        // Assert
        bootstrapPosition.ShouldBeGreaterThanOrEqualTo(0);
        restorePosition.ShouldBeGreaterThan(bootstrapPosition);
        lintPosition.ShouldBeGreaterThan(restorePosition);
        lintJob.IndexOf("dotnet docs verify", StringComparison.Ordinal).ShouldBeGreaterThan(restorePosition);
        lintJob.ShouldNotContain("bash scripts/", StringComparison.Ordinal);
        lintJob.ShouldNotContain("restore-targets", StringComparison.Ordinal);
        lintJob.ShouldNotContain("dev-certs", StringComparison.Ordinal);
    }

    [Fact]
    public void Lint_verifies_action_pins_against_the_shared_manifest_of_the_pinned_revision()
    {
        // Arrange
        var file = RepositoryFile.Workflow("ci.yml");
        var workflow = file.Read();
        var revision = SharedKernelCandidate.Revision();

        // Act
        var lintJob = workflow.Split("  lint:", StringSplitOptions.None)[1];
        var manifest = lintJob.IndexOf("          path: .local/sharedkernel-actions\n", StringComparison.Ordinal);
        var verify = lintJob.IndexOf("dotnet repo verify-action-pins --root . --manifest .local/sharedkernel-actions/.github/action-pins.json", StringComparison.Ordinal);

        // Assert
        manifest.ShouldBeGreaterThanOrEqualTo(0);
        verify.ShouldBeGreaterThan(manifest);
        lintJob.ShouldContain($"          repository: danigutsch/PandaBear.SharedKernel\n          ref: {revision}\n", StringComparison.Ordinal);
        lintJob.ShouldContain("          sparse-checkout: .github\n", StringComparison.Ordinal);
        lintJob.ShouldNotContain("action-pins.local.json", StringComparison.Ordinal);
    }

    [Fact]
    public void Application_ci_does_not_repeat_library_source_API_validation()
    {
        // Arrange
        var file = RepositoryFile.Workflow("ci.yml");

        // Act
        var workflow = file.Read();

        // Assert
        workflow.ShouldNotContain("check-public-api-baselines", StringComparison.Ordinal);
        workflow.ShouldNotContain("  api-compatibility:", StringComparison.Ordinal);
    }

    [Fact]
    public void SharedKernel_workflow_references_are_pinned_to_the_candidate_library_revision()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var revision = SharedKernelCandidate.Revision();

        // Act
        var references = SharedKernelWorkflowReferences.SharedKernelReferences(root)
            .Select(static reference => reference.Revision)
            .ToArray();

        // Assert
        references.ShouldNotBeEmpty();
        references.Where(reference => reference != revision).ShouldBeEmpty($"SharedKernel workflows and actions must use libraryRevision {revision}.");
    }

    [Fact]
    public void Shared_workflow_references_use_one_revision()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var files = SharedKernelWorkflowReferences.WorkflowFiles(root);

        // Act
        var references = SharedKernelWorkflowReferences.SharedKernelReferences(root)
            .Select(static reference => reference.Revision)
            .Concat(files.SelectMany(File.ReadLines)
                .Select(static line => line.Trim())
                .Where(static line => line.StartsWith("source-ref:", StringComparison.Ordinal) || line.StartsWith("revision:", StringComparison.Ordinal))
                .Select(static line => line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim())
                .Where(static value => value.Length > 0))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        // Assert
        references.Length.ShouldBe(1, "Shared workflow, shared action and source-ref values must move together in the pin bump.");
        references[0].Length.ShouldBe(40);
    }
}
