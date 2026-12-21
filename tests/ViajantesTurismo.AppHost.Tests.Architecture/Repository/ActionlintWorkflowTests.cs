using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class ActionlintWorkflowTests
{
    [Fact]
    public async Task Actionlint_cancels_superseded_pull_request_runs_and_keeps_every_other_run()
    {
        // Arrange
        var file = RepositoryFile.Workflow("actionlint.yml");

        // Act
        var workflow = await file.ReadText();

        // Assert
        workflow.ShouldContain(
            "\nconcurrency:\n"
            + "  group: ${{ github.workflow }}-${{ github.event.pull_request.number || github.run_id }}\n"
            + "  cancel-in-progress: ${{ github.event_name == 'pull_request' }}\n",
            StringComparison.Ordinal);
    }
}
