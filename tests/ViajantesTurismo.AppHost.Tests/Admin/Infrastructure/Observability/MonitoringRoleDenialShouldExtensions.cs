using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Observability;

/// <summary>Assertions on the failures that the database raises for the monitoring role.</summary>
internal static class MonitoringRoleDenialShouldExtensions
{
    /// <summary>Asserts that PostgreSQL refused the statement for lack of privilege (SQLSTATE 42501).</summary>
    public static void ShouldBeDeniedForLackOfPrivilege(this PostgresException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        exception.SqlState.ShouldBe("42501");
    }
}
