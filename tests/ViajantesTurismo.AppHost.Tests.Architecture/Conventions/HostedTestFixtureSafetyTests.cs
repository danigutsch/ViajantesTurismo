namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>
/// Pins the guards of <c>HostedTestFixture</c> that no other test reads: telemetry privacy, the shared-infrastructure marker of
/// every application stack, and ownership of the run's files. Restructuring the fixture must not drop them silently.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.AppHostArea)]
public sealed class HostedTestFixtureSafetyTests
{
    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
    public void Fixture_gives_the_shared_collector_the_privacy_and_aspire_configuration()
    {
        // Arrange
        var fixture = HostedTestFixtureSource.ReadNormalized();

        // Assert
        fixture.ShouldContain(
            "builder.AddOpenTelemetryCollectorGateway(CollectorName, Path.Combine(observability, \"otel-collector\", \"privacy.yaml\"), "
            + "Path.Combine(observability, \"otel-collector\", \"aspire.yaml\"))",
            StringComparison.Ordinal);
    }

    [Fact]
    public void Fixture_marks_every_application_stack_as_using_the_shared_infrastructure()
    {
        // Arrange
        var fixture = HostedTestFixtureSource.Read();

        // Act
        var stack = HostedTestFixtureSource.Body(fixture, "private async Task<StackLaunch> PrepareLaunch(");

        // Assert
        stack.ShouldContain("[\"HostedTests:SharedInfrastructure\"] = \"true\"", StringComparison.Ordinal);
    }

    [Fact]
    public void Fixture_bounds_the_postgresql_pools_of_tests_and_application_stacks()
    {
        // Arrange
        var fixture = HostedTestFixtureSource.ReadNormalized();
        string[] databases = ["AdminDatabase", "CatalogDatabase", "SecurityDatabase"];

        // Act
        var boundedStacks = databases.Count(database => fixture.Contains(
            $$"""[$"ConnectionStrings:{ResourceNames.{{database}}}"] = stackPools.ApplyTo(""", StringComparison.Ordinal));

        // Assert
        boundedStacks.ShouldBe(databases.Length, "an unbounded application pool can hold 100 connections");
        fixture.ShouldContain("ApplicationPoolSize = 3;", StringComparison.Ordinal);
        fixture.ShouldContain("TestPoolSize = 5;", StringComparison.Ordinal);
        fixture.ShouldContain("ConnectionIdleSeconds = 15;", StringComparison.Ordinal);
        fixture.ShouldContain(
            "TestPools = new() { MaximumPoolSize = TestPoolSize, ConnectionIdleLifetime = TimeSpan.FromSeconds(ConnectionIdleSeconds),",
            StringComparison.Ordinal);
        fixture.ShouldContain(
            "var stackPools = TestPools with { MaximumPoolSize = ApplicationPoolSize, ApplicationName = $\"vt-stack-{stack}\", };",
            StringComparison.Ordinal);
        fixture.ShouldContain(
            "TestPools.ApplyTo( await (await containers.Get(ResourceNames.DatabaseServer, ct)).Application.GetConnectionString(FixtureDatabaseName, ct));",
            StringComparison.Ordinal,
            "tests that connect through the server connection string get the bounded test pool too");
    }

    [Fact]
    public void Fixture_gives_only_its_disposable_server_the_connection_limit_and_non_durable_settings()
    {
        // Arrange
        var fixture = HostedTestFixtureSource.ReadNormalized();

        // Act
        var infrastructure = HostedTestFixtureSource.Body(HostedTestFixtureSource.Read(), "private async Task<AspireTestApplication> CreateInfrastructure(");
        var nonDurableServers = HostedTestFixtureSource.Count(fixture, ".WithoutDurability()");

        // Assert
        fixture.ShouldContain(
            "ConnectionLimitArguments = [\"-c\", \"max_connections=500\"];",
            StringComparison.Ordinal,
            "uncapped parallel tests need more than the AppHost's 200 connections");
        infrastructure.ShouldContain(
            "builder.AddDatabaseServer(includePgWeb: false).WithoutDurability().WithArgs(ConnectionLimitArguments).WithExplicitStart();",
            StringComparison.Ordinal,
            "each DROP DATABASE forces a checkpoint, which durability makes wait for every concurrent test's writes");
        nonDurableServers.ShouldBe(1, "only the run's own server skips durability");
        fixture.ShouldNotContain("PersistentDataConfigurationKey", StringComparison.Ordinal, "fsync=off is safe only for a server the run throws away");
    }

    [Fact]
    public void Fixture_keeps_the_run_files_in_a_test_workspace_it_removes()
    {
        // Arrange
        var fixture = HostedTestFixtureSource.Read();

        // Act
        var disposal = HostedTestFixtureSource.Body(fixture, "public async ValueTask DisposeAsync()");

        // Assert
        fixture.ShouldContain("TestWorkspace.Create(\"vt-hosted\")", StringComparison.Ordinal);
        fixture.ShouldNotContain("Path.GetTempPath()", StringComparison.Ordinal);
        disposal.ShouldContain("workspace.IsValueCreated ? workspace.Value : null", StringComparison.Ordinal);
    }
}
