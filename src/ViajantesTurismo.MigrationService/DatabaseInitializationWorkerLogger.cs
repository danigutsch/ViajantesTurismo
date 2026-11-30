namespace ViajantesTurismo.MigrationService;

/// <summary>Source-generated log messages for the database initialization worker lifecycle.</summary>
internal static partial class DatabaseInitializationWorkerLogger
{
    [LoggerMessage(1, LogLevel.Information, "Starting database initialization...")]
    public static partial void InitializationStarted(this ILogger logger);

    [LoggerMessage(2, LogLevel.Information, "Database initialization completed.")]
    public static partial void InitializationCompleted(this ILogger logger);

    [LoggerMessage(3, LogLevel.Error, "Database initialization failed. Failure type: {FailureType}.")]
    public static partial void InitializationFailed(this ILogger logger, string failureType);

    [LoggerMessage(4, LogLevel.Information, "Database initialization cancelled.")]
    public static partial void InitializationCancelled(this ILogger logger);

    [LoggerMessage(5, LogLevel.Information, "Schema changes belong to the governed executor. Verifying the expected schema state without writing.")]
    public static partial void GovernedVerificationStarted(this ILogger logger);

    [LoggerMessage(6, LogLevel.Warning, "The initializer applies schema changes itself in the {EnvironmentName} environment. Leave SchemaChanges:Owner unset, or set GovernedExecutor, where the governed executor owns them.")]
    public static partial void RuntimeMigrationsOutsideDevelopment(this ILogger logger, string environmentName);

    [LoggerMessage(7, LogLevel.Error, "{Store} is not at the schema state this release expects: {Detail}. Run the governed migration executor first.")]
    public static partial void SchemaNotAtGovernedState(this ILogger logger, string store, string detail);
}
