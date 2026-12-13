using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.DatabaseInitializer;

/// <summary>Checks the database initializer's command dispatch and supported host arguments.</summary>
[TestScope(TestScope.Integration)]
public sealed class DatabaseInitializerArgumentsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("exectue")]
    [InlineData("Contract")]
    public async Task An_unknown_command_returns_usage_before_host_configuration(string command)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await DatabaseInitializerProcess.RunWithoutDatabase([command], ct);

        // Assert
        result.StandardError.ShouldContain("Unknown command.", StringComparison.Ordinal);
        result.ExitCode.ShouldBe(2);
        result.StandardOutput.ShouldBe(string.Empty);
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
        string[] arguments = string.IsNullOrEmpty(option) ? [] : [option];
        if (!string.IsNullOrEmpty(value))
        {
            arguments = [.. arguments, value];
        }

        // Act
        var result = await DatabaseInitializerProcess.RunWithoutDatabase(arguments, ct);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.StandardError.Trim().ShouldBe("System.InvalidOperationException");
    }

    [Fact]
    public async Task The_report_command_retains_its_own_usage_response()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await DatabaseInitializerProcess.RunWithoutDatabase(["report"], ct);

        // Assert
        result.ExitCode.ShouldBe(2);
        result.StandardError.ShouldContain("Usage: report finalized-artifacts", StringComparison.Ordinal);
        result.StandardOutput.ShouldBe(string.Empty);
    }
}
