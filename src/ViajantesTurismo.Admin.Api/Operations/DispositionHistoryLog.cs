namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>Log messages of the disposition history endpoints. They carry no file content, file name or identifier of a person.</summary>
internal static partial class DispositionHistoryLog
{
    /// <summary>Records that the scanner failed and the upload was refused.</summary>
    [LoggerMessage(
        EventId = 1,
        EventName = nameof(DispositionHistoryScannerFailed),
        Level = LogLevel.Warning,
        Message = "Disposition history export scanner failed; the replay was refused. Failure type: {FailureType}.")]
    public static partial void DispositionHistoryScannerFailed(this ILogger logger, string failureType);
}
