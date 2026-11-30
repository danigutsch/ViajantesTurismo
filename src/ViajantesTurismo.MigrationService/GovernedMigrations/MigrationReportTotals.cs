namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>Sums an execution report over its steps.</summary>
/// <param name="Steps">The steps the command selected.</param>
/// <param name="Completed">The steps this invocation completed.</param>
/// <param name="AlreadyCompleted">The steps an earlier invocation had completed.</param>
/// <param name="Failed">The steps that failed.</param>
/// <param name="NotStarted">The steps not reached.</param>
/// <param name="AffectedRows">The rows committed by the data batches of this invocation.</param>
/// <param name="DurationMilliseconds">The summed elapsed time of the steps that ran.</param>
internal sealed record MigrationReportTotals(
    int Steps,
    int Completed,
    int AlreadyCompleted,
    int Failed,
    int NotStarted,
    long AffectedRows,
    double DurationMilliseconds);
