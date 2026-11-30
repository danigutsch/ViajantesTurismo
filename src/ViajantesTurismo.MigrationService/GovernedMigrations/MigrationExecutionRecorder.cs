using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>
/// Collects the timing, budgets and outcome of each step of one executor invocation and writes them as a review
/// artifact. It records manifest identifiers, digests, counts and sanitized failure codes only: no SQL text, no
/// parameter values, no connection settings and no database error messages.
/// </summary>
internal sealed class MigrationExecutionRecorder(string path, string action, string sourceRelease, TimeProvider clock)
{
    private const int ReportSchemaVersion = 1;
    private const string Completed = "completed";
    private const string AlreadyCompleted = "alreadyCompleted";
    private const string Failed = "failed";
    private const string NotStarted = "notStarted";
    private readonly List<MigrationStepReport> steps = [];
    private MigrationManifest? manifest;
    private string manifestDigest = string.Empty;
    private string fullPath = string.Empty;
    private DateTimeOffset startedAt;
    private long startedTimestamp;
    private int active = -1;
    private long activeTimestamp;
    private string outcome = Failed;
    private string? failureCode;

    /// <summary>Whether a validated manifest was bound, so a report can identify what ran.</summary>
    internal bool IsBound => manifest is not null;

    /// <summary>
    /// Binds the validated manifest and the steps this command selects, and refuses a report path that would
    /// replace earlier evidence or that cannot be created, before any database work starts.
    /// </summary>
    internal void Bind(MigrationManifest validated, string digest, IReadOnlyList<MigrationStep> selected, bool recoveryRun)
    {
        var target = Path.GetFullPath(path);
        if (File.Exists(target) || Directory.Exists(target) || !Directory.Exists(Path.GetDirectoryName(target)))
        {
            throw new InvalidDataException("The migration report path already exists or its directory is missing.");
        }

        fullPath = target;
        manifestDigest = digest;
        foreach (var step in selected)
        {
            var phase = recoveryRun ? "recover" : Name(step.Phase.ToString());
            steps.Add(new MigrationStepReport(
                $"{phase}-{step.Order.ToString(CultureInfo.InvariantCulture)}", phase, step.Order, Name(step.Transaction.ToString()),
                step.Sha256.ToUpperInvariant(), step.TimeoutSeconds, step.LockTimeoutSeconds, NotStarted,
                StartedAt: null, FinishedAt: null, DurationMilliseconds: null, FailureCode: null, AffectedRows: null, Batches: null));
        }

        startedAt = clock.GetUtcNow();
        startedTimestamp = clock.GetTimestamp();
        manifest = validated;
    }

    /// <summary>Marks a step an earlier invocation completed with the same script digest.</summary>
    internal void Skip(int index) => steps[index] = steps[index] with { Outcome = AlreadyCompleted };

    /// <summary>Starts timing a step immediately before its precondition checks and dispatch.</summary>
    internal void Begin(int index)
    {
        active = index;
        activeTimestamp = clock.GetTimestamp();
        steps[index] = steps[index] with
        {
            StartedAt = clock.GetUtcNow()
        };
    }

    /// <summary>Ends the active step with its failure code, if any, and the rows and batches its data login committed.</summary>
    internal void End(string? failure, long? affectedRows, int? batches)
    {
        if (active < 0)
        {
            return;
        }

        steps[active] = steps[active] with
        {
            Outcome = failure is null ? Completed : Failed,
            FinishedAt = clock.GetUtcNow(),
            DurationMilliseconds = Milliseconds(clock.GetElapsedTime(activeTimestamp)),
            FailureCode = failure,
            AffectedRows = affectedRows,
            Batches = batches,
        };
        active = -1;
    }

    /// <summary>Records that every selected step completed; contract steps may still be pending for <c>execute</c>.</summary>
    internal void Conclude(bool contractPending) => outcome = contractPending ? "prepared" : Completed;

    /// <summary>Records a failure outside any step, or closes the step that was running when it happened.</summary>
    internal void Fail(string code)
    {
        if (active >= 0)
        {
            End(code, affectedRows: null, batches: null);
            return;
        }

        failureCode = code;
    }

    /// <summary>Records an operator interruption, closing the step that was running.</summary>
    internal void Interrupt()
    {
        Fail("cancelled");
        outcome = "interrupted";
    }

    /// <summary>
    /// Writes the report as a new file and prints its digest and totals. A report that cannot be written turns a
    /// successful status into a failure, because the requested review evidence is missing.
    /// </summary>
    internal async Task<int> Write(int status, TextWriter output, TextWriter error)
    {
        var report = Build();
        var content = JsonSerializer.SerializeToUtf8Bytes(report, MigrationReportJsonContext.Default.MigrationExecutionReport);
        try
        {
            var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using (file.ConfigureAwait(false))
            {
                await file.WriteAsync(content, CancellationToken.None);
                await file.WriteAsync("\n"u8.ToArray(), CancellationToken.None);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await error.WriteLineAsync("Cannot write the migration report.");
            return status == 0 ? 1 : status;
        }

        var written = await File.ReadAllBytesAsync(fullPath, CancellationToken.None);
        var totals = report.Totals;
        await output.WriteLineAsync($"report sha256 {Convert.ToHexString(SHA256.HashData(written))}");
        await output.WriteLineAsync(string.Create(CultureInfo.InvariantCulture,
            $"report totals steps={totals.Steps} completed={totals.Completed} alreadyCompleted={totals.AlreadyCompleted} failed={totals.Failed} notStarted={totals.NotStarted} affectedRows={totals.AffectedRows} durationMs={totals.DurationMilliseconds}"));
        return status;
    }

    private MigrationExecutionReport Build()
    {
        var bound = manifest ?? throw new InvalidOperationException("The report has no validated manifest.");
        var totals = new MigrationReportTotals(
            steps.Count,
            steps.Count(static step => step.Outcome == Completed),
            steps.Count(static step => step.Outcome == AlreadyCompleted),
            steps.Count(static step => step.Outcome == Failed),
            steps.Count(static step => step.Outcome == NotStarted),
            steps.Sum(static step => step.AffectedRows ?? 0),
            Math.Round(steps.Sum(static step => step.DurationMilliseconds ?? 0), 3));
        return new MigrationExecutionReport(
            ReportSchemaVersion, action, bound.Context, bound.MigrationId, manifestDigest, sourceRelease, bound.TargetRelease,
            MigrationAttemptJournal.ToolVersion, startedAt, clock.GetUtcNow(), Milliseconds(clock.GetElapsedTime(startedTimestamp)),
            outcome, failureCode, [.. steps], totals);
    }

    private static double Milliseconds(TimeSpan elapsed) => Math.Round(elapsed.TotalMilliseconds, 3);

    private static string Name(string value) => JsonNamingPolicy.CamelCase.ConvertName(value);
}
