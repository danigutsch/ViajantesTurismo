using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class ActionlintWorkflowTests
{
    [Fact]
    public async Task Actionlint_cancels_superseded_pull_request_runs_and_keeps_every_other_run()
    {
        // Arrange
        var path = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), ".github", "workflows", "actionlint.yml");

        // Act
        var workflow = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);

        // Assert
        workflow.ShouldContain(
            "\nconcurrency:\n"
            + "  group: ${{ github.workflow }}-${{ github.event.pull_request.number || github.run_id }}\n"
            + "  cancel-in-progress: ${{ github.event_name == 'pull_request' }}\n",
            StringComparison.Ordinal);
    }
}
