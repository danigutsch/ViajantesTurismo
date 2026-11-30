namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>The review artifact of one executor invocation: identifiers, digests, budgets, timing, counts and outcomes only.</summary>
/// <param name="SchemaVersion">The version of this report contract.</param>
/// <param name="Action">The invoked command: <c>execute</c>, <c>contract</c> or <c>recover</c>.</param>
/// <param name="Context">The bounded context of the manifest.</param>
/// <param name="MigrationId">The migration identity within the context.</param>
/// <param name="ManifestSha256">The digest of the exact manifest bytes.</param>
/// <param name="SourceRelease">The source release selected for this run.</param>
/// <param name="TargetRelease">The release the manifest prepares.</param>
/// <param name="ToolVersion">The executor version.</param>
/// <param name="StartedAt">The executor clock when the validated run began.</param>
/// <param name="FinishedAt">The executor clock when the run ended.</param>
/// <param name="DurationMilliseconds">The elapsed time of the run, including connection setup and journal work.</param>
/// <param name="Outcome"><c>completed</c>, <c>prepared</c> when contract steps remain, <c>failed</c> or <c>interrupted</c>.</param>
/// <param name="FailureCode">The sanitized code of a failure outside any step; <see langword="null"/> otherwise.</param>
/// <param name="Steps">Every step this command selects, in execution order.</param>
/// <param name="Totals">The counts and sums over <paramref name="Steps"/>.</param>
internal sealed record MigrationExecutionReport(
    int SchemaVersion,
    string Action,
    string Context,
    string MigrationId,
    string ManifestSha256,
    string SourceRelease,
    string TargetRelease,
    string ToolVersion,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    double DurationMilliseconds,
    string Outcome,
    string? FailureCode,
    IReadOnlyList<MigrationStepReport> Steps,
    MigrationReportTotals Totals);
