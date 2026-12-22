namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Observability;

/// <summary>Expectations on <see cref="PostgreSqlMetricRun"/>.</summary>
internal static class PostgreSqlMetricRunShouldExtensions
{
    /// <summary>Asserts the probe command ran against the database and the metrics were flushed, so the exported points are trustworthy.</summary>
    /// <param name="run">The metric run.</param>
    /// <param name="poolName">The pool the run exercised.</param>
    public static void ShouldHaveRunItsProbe(this PostgreSqlMetricRun run, string poolName)
    {
        if (poolName == "management-ticket-cache")
        {
            run.CachedValue.ShouldBeNull();
        }
        else
        {
            run.ProbeResult.ShouldBe(PostgreSqlMetricScenario.Probe);
        }

        run.Flushed.ShouldBeTrue();
    }
}
