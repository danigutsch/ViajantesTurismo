using Microsoft.Extensions.Logging;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Assertions about the logs a public site wrote.</summary>
internal static class RecordedLogsShouldExtensions
{
    /// <summary>Exactly one record has the event name, and it is a warning with the message.</summary>
    public static void ShouldHaveOneWarning(this RecordingLoggerProvider logs, string eventName, string message)
    {
        var entry = logs.Records.Where(record => record.EventId.Name == eventName).ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldBe(message);
    }
}
