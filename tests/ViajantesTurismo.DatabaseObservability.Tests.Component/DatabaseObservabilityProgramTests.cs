using SharedKernel.Testing;

namespace ViajantesTurismo.DatabaseObservability.Tests.Component;

[Trait(TestTraitNames.ScopeName, "component")]
public sealed class DatabaseObservabilityProgramTests
{
    [Fact]
    public async Task The_service_starts_with_monitoring_disabled_and_exits_when_its_host_is_stopped()
    {
        // Arrange
        using var program = new DatabaseObservabilityProgramScenario();
        string[] args = ["--DatabaseObservability:PostgreSqlIndexHealth:Enabled=false"];

        // Act
        await program.Run(args, TestContext.Current.CancellationToken);

        // Assert
        program.StartedHosts.ShouldBe(1);
    }

    [Fact]
    public async Task The_service_refuses_to_start_when_monitoring_is_enabled_without_its_connection_strings()
    {
        // Arrange
        using var program = new DatabaseObservabilityProgramScenario();
        string[] args = ["--DatabaseObservability:PostgreSqlIndexHealth:Enabled=true"];
        Func<Task> run = async () => await program.Run(args, TestContext.Current.CancellationToken);

        // Act
        var exception = await run.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("dedicated Admin and Catalog connection strings", StringComparison.Ordinal);
        program.StartedHosts.ShouldBe(0);
    }
}
