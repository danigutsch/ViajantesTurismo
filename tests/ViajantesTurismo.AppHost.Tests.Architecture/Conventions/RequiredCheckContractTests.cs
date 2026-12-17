using SharedKernel.Testing;
using static ViajantesTurismo.AppHost.Tests.Architecture.Conventions.RequiredCheckContractTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class RequiredCheckContractTests
{
    [Fact]
    public void Required_checks_match_workflow_jobs_that_ignore_unrelated_label_events()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var checks = ReadRequiredChecks(Path.Combine(root, "docs", "ci", "governance.md"));

        // Act
        var failures = checks.Select(check => VerifyRequiredCheck(root, check.Name, check.Workflow)).OfType<string>().ToArray();

        // Assert
        checks.Select(static check => check.Name).ToArray().ShouldBe(
            ["Build and Test", "Lint", "Dependency Review", "Secret Scan", "Quality Gate", "PR Metadata"]);
        failures.ShouldBeEmpty(string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Governance_names_the_reported_check_of_every_required_job_that_calls_a_reusable_workflow()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var governancePath = Path.Combine(root, "docs", "ci", "governance.md");
        var governance = File.ReadAllText(governancePath).ReplaceLineEndings(" ");

        // Act
        var unnamed = ReadRequiredChecks(governancePath)
            .Where(check => CallsReusableWorkflow(root, check.Name, check.Workflow))
            .Where(check => !governance.Contains($"`{check.Name} / ", StringComparison.Ordinal))
            .Select(static check => check.Name)
            .ToArray();

        // Assert
        unnamed.ShouldBeEmpty();
    }
}
