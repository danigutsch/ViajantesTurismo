using System.Text.Json;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraits.DocumentationCategory)]
public sealed class PostgreSqlObservabilityDashboardTests
{
    [Fact]
    public void Server_dashboard_shows_only_the_approved_connection_gauges()
    {
        // Arrange
        var dashboardPath = Path.Combine(
            RepositoryRoot.Locate("ViajantesTurismo.slnx"), "observability", "grafana", "dashboards", "postgresql-server-health.json");

        // Act
        var hasDashboard = File.Exists(dashboardPath);

        // Assert
        hasDashboard.ShouldBeTrue("The approved PostgreSQL server gauges need a dedicated provisioned dashboard.");
        using var dashboard = JsonDocument.Parse(File.ReadAllText(dashboardPath));
        dashboard.RootElement.GetProperty("uid").GetString().ShouldBe("postgresql-server-health");
        var dataPanels = dashboard.RootElement.GetProperty("panels").EnumerateArray()
            .Where(panel => panel.TryGetProperty("targets", out _))
            .ToArray();
        var panel = dataPanels.ShouldHaveSingleItem();
        panel.GetProperty("fieldConfig").GetProperty("defaults").GetProperty("unit").GetString().ShouldBe("short");
        panel.GetProperty("verify").GetString().ShouldBe("idle-ok");
        var expressions = panel.GetProperty("targets").EnumerateArray()
            .Select(target => target.GetProperty("expr").GetString())
            .ToArray();
        expressions.ShouldBe(["max(postgresql_server_connections_used)", "max(postgresql_server_connections_limit)"]);
    }
}
