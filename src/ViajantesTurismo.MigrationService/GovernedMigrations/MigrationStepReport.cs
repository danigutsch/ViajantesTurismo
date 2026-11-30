namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>Reports one step of an executor invocation against the budgets its manifest declares.</summary>
/// <param name="Id">The journal identity of the step within its migration: phase and order.</param>
/// <param name="Phase">The journal phase: <c>expand</c>, <c>data</c>, <c>verify</c>, <c>contract</c> or <c>recover</c>.</param>
/// <param name="Order">The declared order of the step.</param>
/// <param name="Transaction">The transaction policy: <c>atomic</c>, <c>batched</c> or <c>online</c>.</param>
/// <param name="ScriptSha256">The digest of the reviewed script bytes.</param>
/// <param name="TimeoutSeconds">The statement budget applied to each statement of the step.</param>
/// <param name="LockTimeoutSeconds">The lock acquisition budget applied to each statement of the step.</param>
/// <param name="Outcome"><c>completed</c>, <c>alreadyCompleted</c>, <c>failed</c> or <c>notStarted</c>.</param>
/// <param name="StartedAt">The executor clock when the step was dispatched; <see langword="null"/> when it did not run.</param>
/// <param name="FinishedAt">The executor clock when the step ended; <see langword="null"/> when it did not run.</param>
/// <param name="DurationMilliseconds">The elapsed time of the whole step; <see langword="null"/> when it did not run.</param>
/// <param name="FailureCode">The sanitized failure code, such as an SQLSTATE; <see langword="null"/> without a failure.</param>
/// <param name="AffectedRows">The rows committed by the data batches of this invocation; <see langword="null"/> for other steps.</param>
/// <param name="Batches">The data batches committed by this invocation; <see langword="null"/> for other steps.</param>
internal sealed record MigrationStepReport(
    string Id,
    string Phase,
    int Order,
    string Transaction,
    string ScriptSha256,
    int TimeoutSeconds,
    int LockTimeoutSeconds,
    string Outcome,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    double? DurationMilliseconds,
    string? FailureCode,
    long? AffectedRows,
    int? Batches);
