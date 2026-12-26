using System.Text.Json;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class ConsumerSetupContractTests
{
    [Fact]
    public async Task Devcontainer_ci_stages_candidate_and_tools_before_validating_the_container()
    {
        // Arrange
        var file = RepositoryFile.Workflow("devcontainer-smoke.yml");

        // Act
        var workflow = await file.ReadText();
        var prerequisites = workflow.IndexOf("uses: danigutsch/PandaBear.SharedKernel/.github/actions/stage-candidate@", StringComparison.Ordinal);
        var smoke = workflow.IndexOf("if: steps.validation-mode.outputs.mode == 'smoke'\n        run: dotnet repo verify-devcontainer --exec \"$VERIFY_TOOLCHAINS\" --root .", StringComparison.Ordinal);
        var full = workflow.IndexOf("if: steps.validation-mode.outputs.mode == 'full'", StringComparison.Ordinal);
        var fullStep = workflow[full..].Split("\n\n", StringSplitOptions.None)[0];

        // Assert
        prerequisites.ShouldBeGreaterThan(-1);
        smoke.ShouldBeGreaterThan(prerequisites);
        full.ShouldBeGreaterThan(prerequisites);
        fullStep.ShouldContain("verify-devcontainer --exec \"$VERIFY_TOOLCHAINS\"", StringComparison.Ordinal);
        fullStep.ShouldContain("--exec \"$INSTALL_PLAYWRIGHT_DEPENDENCIES\" --exec \"$RUN_TEST_SLICES\" --root .", StringComparison.Ordinal);
        workflow.ShouldContain("dotnet ci select --selection \"${selection}\"", StringComparison.Ordinal);
        workflow.ShouldContain(
            "dotnet ci run --slice \"${slice}\" --selection \"${selection}\" --install-playwright",
            StringComparison.Ordinal);
        workflow.ShouldContain("    paths:\n      - .devcontainer/**\n      - .github/workflows/devcontainer-smoke.yml\n      - global.json\n      - setup-dev.sh\n  schedule:", StringComparison.Ordinal);
        workflow.ShouldContain("path: TestResults/devcontainer-smoke/**", StringComparison.Ordinal);
        workflow.ShouldNotContain("restore-local-tools", StringComparison.Ordinal);
        workflow.ShouldNotContain("scripts/", StringComparison.Ordinal);
        workflow.Split("uses: actions/checkout@", StringSplitOptions.None).Skip(1)
            .Where(static checkout => !checkout.Split("\n      - ", StringSplitOptions.None)[0].Contains("persist-credentials: false", StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData("setup-dev.sh", "restore_dotnet_dependencies\n", "(--repository danigutsch/PandaBear.SharedKernel)")]
    [InlineData("setup-dev.ps1", "Restore-DotNetDependencies\n", "'--repository', 'danigutsch/PandaBear.SharedKernel'")]
    public async Task Setup_stages_the_pinned_candidate_from_a_sparse_ci_tool_build_before_restoring(string script, string restoreCommand, string defaultSource)
    {
        // Arrange
        var file = RepositoryFile.At(script);

        // Act
        var content = await file.ReadText();
        var stage = content.IndexOf("stage-candidate --pin .config/sharedkernel-candidate.json", StringComparison.Ordinal);
        var restore = content.LastIndexOf(restoreCommand, StringComparison.Ordinal);

        // Assert
        stage.ShouldBeGreaterThan(-1);
        restore.ShouldBeGreaterThan(stage);
        content.ShouldContain("--output .local/sharedkernel-feed", StringComparison.Ordinal);
        content.ShouldContain(defaultSource, StringComparison.Ordinal);
        content.ShouldContain("git clone --filter=blob:none --no-checkout https://github.com/danigutsch/PandaBear.SharedKernel.git", StringComparison.Ordinal);
        content.ShouldContain("sparse-checkout set --cone src tools", StringComparison.Ordinal);
        content.ShouldContain(".local/sharedkernel-source/SharedKernel.CI.Tool", StringComparison.Ordinal);
        content.ShouldContain("remote.origin.promisor", StringComparison.Ordinal);
        content.ShouldContain("dotnet restore tools/SharedKernel.CI.Tool --locked-mode", StringComparison.Ordinal);
        content.ShouldContain("dotnet build tools/SharedKernel.CI.Tool -c Release --no-restore", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Devcontainer_marks_the_tool_checkout_safe_before_running_setup()
    {
        // Arrange
        var file = RepositoryFile.At(".devcontainer", "on-create.sh");

        // Act
        var content = await file.ReadText();
        var safeDirectory = content.IndexOf("\"${WORKSPACE_FOLDER}/.local/sharedkernel-source/SharedKernel.CI.Tool\"", StringComparison.Ordinal);
        var setup = content.IndexOf("bash \"${WORKSPACE_FOLDER}/setup-dev.sh\"", StringComparison.Ordinal);

        // Assert
        safeDirectory.ShouldBeGreaterThan(-1);
        setup.ShouldBeGreaterThan(safeDirectory);
    }

    [Fact]
    public async Task Devcontainer_image_is_pinned_by_digest_alone()
    {
        // Arrange

        // Act
        var configuration = await RepositoryFile.At(".devcontainer", "devcontainer.json").ReadText();
        var image = configuration.Split('\n').Where(static line => line.TrimStart().StartsWith("\"image\":", StringComparison.Ordinal)).ShouldHaveSingleItem();

        // Assert
        image.ShouldMatch("^\\s*\"image\": \"[a-z0-9./-]+@sha256:[0-9a-f]{64}\",$");
    }

    [Fact]
    public async Task Devcontainer_setup_gives_the_user_the_local_share_directory_that_the_k6_library_materializes_into()
    {
        // Arrange

        // Act
        var onCreate = await RepositoryFile.At(".devcontainer", "on-create.sh").ReadText();

        // Assert
        onCreate.ShouldContain("sudo chown vscode:vscode /home/vscode/.local /home/vscode/.local/share", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Minimal_environment_builds_keep_the_container_flag_that_selects_the_container_build_paths()
    {
        // Arrange

        // Act
        var props = await RepositoryFile.At("Directory.Build.props").ReadText();
        var postStart = await RepositoryFile.At(".devcontainer", "post-start.sh").ReadText();
        var configuration = await RepositoryFile.At(".config", "sharedkernel-ci.json").ReadText();
        using var document = JsonDocument.Parse(configuration);
        var targets = document.RootElement.GetProperty("openApi").EnumerateArray().ToArray();

        // Assert
        props.ShouldContain("Condition=\"'$(REMOTE_CONTAINERS)' == 'true'\"", StringComparison.Ordinal);
        props.ShouldNotContain("viajantesturismo-devcontainer", StringComparison.Ordinal);
        postStart.ShouldNotContain("viajantesturismo-devcontainer", StringComparison.Ordinal);
        targets.ShouldNotBeEmpty();
        targets.ShouldAllSatisfy(static target => target.GetProperty("preserveEnvironment").EnumerateArray().Select(static name => name.GetString()).ShouldContain("REMOTE_CONTAINERS"));
    }

    [Theory]
    [InlineData("ci.yml")]
    [InlineData("dependency-review.yml")]
    [InlineData("release-prep.yml")]
    [InlineData("devcontainer-smoke.yml")]
    public async Task Workflow_callers_pass_repository_overrides_through_explicit_action_inputs(string workflowName)
    {
        // Arrange
        var file = RepositoryFile.Workflow(workflowName);
        var workflow = await file.ReadText();

        // Act
        const string actionPath = "uses: danigutsch/PandaBear.SharedKernel/.github/actions/stage-candidate@";
        var calls = workflow.Split(actionPath, StringSplitOptions.None)
            .Skip(1)
            .ToArray();

        // Assert
        calls.Length.ShouldBeGreaterThan(0);
        foreach (var call in calls)
        {
            var step = call.Split("\n      - ", StringSplitOptions.None)[0];
            step.ShouldContain("        with:\n", StringComparison.Ordinal);
            step.ShouldContain("          library-root: ${{ vars.SHAREDKERNEL_LIBRARY_ROOT }}", StringComparison.Ordinal);
            step.ShouldContain("          candidate-feed: ${{ vars.SHAREDKERNEL_CANDIDATE_FEED }}", StringComparison.Ordinal);
        }
    }
}
