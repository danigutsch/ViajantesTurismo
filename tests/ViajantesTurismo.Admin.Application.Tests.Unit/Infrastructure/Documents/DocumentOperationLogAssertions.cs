using Microsoft.Extensions.Logging;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Assertions on the completion log of a document operation.</summary>
internal static class DocumentOperationLogAssertions
{
    /// <summary>Asserts that exactly one completion record was logged at the level and without an exception, and returns it.</summary>
    public static RecordedLog ShouldHaveLoggedOneCompletedOperation(this RecordingLoggerProvider logs, LogLevel level)
    {
        ArgumentNullException.ThrowIfNull(logs);

        var operationLog = logs.Records.Where(record => record.EventId.Name == "DocumentOperationCompleted").ShouldHaveSingleItem();
        operationLog.Level.ShouldBe(level);
        operationLog.Exception.ShouldBeNull();
        return operationLog;
    }
}
