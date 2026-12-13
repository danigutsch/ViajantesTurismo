using System.Globalization;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>Reads the devcontainer smoke workflow and runs its mode selection for a given day.</summary>
internal static class DevcontainerSmokeWorkflow
{
    /// <summary>The first line of the step that selects the validation mode.</summary>
    public const string SelectStep = "      - name: Select devcontainer validation mode\n";

    /// <summary>Reads the workflow file from the repository.</summary>
    public static async Task<string> Read(CancellationToken ct) =>
        await File.ReadAllTextAsync(
            Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), ".github", "workflows", "devcontainer-smoke.yml"),
            ct);

    /// <summary>Runs the mode selection script of <paramref name="workflow"/> as if the UTC date were <paramref name="today"/>.</summary>
    /// <returns>The exit code of the script and the mode it wrote, or an empty mode when it wrote none.</returns>
    public static async Task<(int ExitCode, string Mode)> SelectMode(
        string workflow, string eventName, string schedule, string dispatchMode, DateOnly today, CancellationToken ct)
    {
        var step = workflow.Split(SelectStep, StringSplitOptions.None)[1]
            .Split("\n      - name: ", StringSplitOptions.None)[0];
        var script = step.Split("        run: |\n", StringSplitOptions.None)[1];
        var day = today.Day.ToString("00", CultureInfo.InvariantCulture);
        using var workspace = new TemporaryWorkspace();
        workspace.WriteFile("select.sh", $"date() {{ [[ \"$*\" == '-u +%d' ]] || exit 64; echo {day}; }}\n{script}");
        workspace.WriteFile("output", string.Empty);

        var result = await TestProcess.Run("bash", workspace.RootPath, ["select.sh"],
            ct, new Dictionary<string, string?>
            {
                ["GITHUB_OUTPUT"] = Path.Combine(workspace.RootPath, "output"),
                ["EVENT_NAME"] = eventName,
                ["EVENT_SCHEDULE"] = schedule,
                ["DISPATCH_MODE"] = dispatchMode
            });

        var output = workspace.ReadFile("output").Trim();
        return (result.ExitCode, output.StartsWith("mode=", StringComparison.Ordinal) ? output["mode=".Length..] : output);
    }
}
