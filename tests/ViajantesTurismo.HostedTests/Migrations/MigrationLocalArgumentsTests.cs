using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks the migration executable's command dispatch and supported host arguments.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationLocalArgumentsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("exectue")]
    [InlineData("Contract")]
    public async Task An_unknown_migration_command_returns_usage_before_host_configuration(string command)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await MigrationExecutionPostgreSqlScenario.RunLocalWithoutDatabase([command], ct);

        // Assert
        result.Error.ShouldContain("Unknown migration command.", StringComparison.Ordinal);
        result.ExitCode.ShouldBe(2);
        result.Output.ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("--environment=Production", "")]
    [InlineData("/environment=Production", "")]
    [InlineData("environment=Production", "")]
    [InlineData("--environment", "Production")]
    public async Task Supported_initializer_arguments_still_reach_host_configuration(string option, string value)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        string[] arguments = option.Length == 0 ? [] : [option];
        if (value.Length != 0)
        {
            arguments = [.. arguments, value];
        }

        // Act
        var result = await MigrationExecutionPostgreSqlScenario.RunLocalWithoutDatabase(arguments, ct);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.Trim().ShouldBe("System.ArgumentException");
    }

    [Fact]
    public async Task The_report_command_retains_its_own_usage_response()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await MigrationExecutionPostgreSqlScenario.RunLocalWithoutDatabase(["report"], ct);

        // Assert
        result.ExitCode.ShouldBe(2);
        result.Error.ShouldContain("Usage: report finalized-artifacts", StringComparison.Ordinal);
        result.Output.ShouldBe(string.Empty);
    }
}
