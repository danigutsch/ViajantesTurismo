using System.Globalization;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class DevcontainerScheduleTests
{
    private const string WeeklySchedule = "0 6 * * 1";
    private const string MonthlySchedule = "0 6 1 * *";

    [Theory]
    [InlineData("2026-11-30", "smoke")]
    [InlineData("2026-12-01", "full")]
    [InlineData("2027-02-01", "full")]
    public async Task Scheduled_runs_validate_the_devcontainer_once_per_day(string day, string expected)
    {
        // Arrange
        var date = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var workflow = await DevcontainerSmokeWorkflow.Read(TestContext.Current.CancellationToken);
        var due = new List<string>();
        if (date.DayOfWeek == DayOfWeek.Monday)
        {
            due.Add(WeeklySchedule);
        }

        if (date.Day == 1)
        {
            due.Add(MonthlySchedule);
        }

        // Act
        var modes = new List<string>();
        foreach (var schedule in due)
        {
            var (exitCode, mode) = await DevcontainerSmokeWorkflow.SelectMode(
                workflow, "schedule", schedule, "smoke", date, TestContext.Current.CancellationToken);
            exitCode.ShouldBe(0);
            modes.Add(mode);
        }

        // Assert
        workflow.ShouldContain($"  schedule:\n    - cron: '{WeeklySchedule}'\n    - cron: '{MonthlySchedule}'\n", StringComparison.Ordinal);
        workflow.ShouldContain("github.event_name == 'schedule' && github.event.schedule || ", StringComparison.Ordinal);
        modes.Where(static mode => mode != "skip").ShouldBe([expected]);
    }

    [Theory]
    [InlineData("push", "smoke", "smoke")]
    [InlineData("workflow_dispatch", "smoke", "smoke")]
    [InlineData("workflow_dispatch", "full", "full")]
    public async Task Pushes_and_manual_runs_ignore_the_calendar(string eventName, string dispatchMode, string expected)
    {
        // Arrange
        var workflow = await DevcontainerSmokeWorkflow.Read(TestContext.Current.CancellationToken);

        // Act
        var (exitCode, mode) = await DevcontainerSmokeWorkflow.SelectMode(
            workflow, eventName, string.Empty, dispatchMode, new DateOnly(2027, 2, 1), TestContext.Current.CancellationToken);

        // Assert
        exitCode.ShouldBe(0);
        mode.ShouldBe(expected);
    }

    [Fact]
    public async Task An_undeclared_schedule_fails_instead_of_choosing_a_mode()
    {
        // Arrange
        var workflow = await DevcontainerSmokeWorkflow.Read(TestContext.Current.CancellationToken);

        // Act
        var (exitCode, mode) = await DevcontainerSmokeWorkflow.SelectMode(
            workflow, "schedule", "0 6 * * 2", "smoke", new DateOnly(2026, 12, 1), TestContext.Current.CancellationToken);

        // Assert
        exitCode.ShouldNotBe(0);
        mode.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_skipped_weekly_run_does_no_work_after_selecting_its_mode()
    {
        // Arrange
        var workflow = await DevcontainerSmokeWorkflow.Read(TestContext.Current.CancellationToken);

        // Act
        var steps = workflow.Split("    steps:\n", StringSplitOptions.None)[1];
        var later = steps.Split(DevcontainerSmokeWorkflow.SelectStep, StringSplitOptions.None)[1]
            .Split("\n      - name: ", StringSplitOptions.None)
            .Skip(1)
            .ToArray();

        // Assert
        steps.ShouldStartWith(DevcontainerSmokeWorkflow.SelectStep, StringComparison.Ordinal);
        later.Length.ShouldBe(7);
        later.Where(static step => !step.Contains("        if: ", StringComparison.Ordinal)).ShouldBeEmpty();
        later.Where(static step => step.Contains("if: steps.validation-mode.outputs.mode != 'skip'", StringComparison.Ordinal))
            .Select(static step => step.Split('\n')[0])
            .ShouldBe(["Checkout repository", "Set up the SDK", "Stage the pinned SharedKernel candidate", "Restore .NET local tools"]);
    }
}
