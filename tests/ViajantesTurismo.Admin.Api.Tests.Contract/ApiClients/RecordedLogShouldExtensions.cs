using Microsoft.Extensions.Logging;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Expectations on the log entries of an admin contract client.</summary>
internal static class RecordedLogShouldExtensions
{
    /// <summary>Expects a warning with the exact message.</summary>
    /// <param name="entry">The log entry.</param>
    /// <param name="message">The expected message.</param>
    public static void ShouldBeWarning(this RecordedLog entry, string message)
    {
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldBe(message);
    }

    /// <summary>Expects that neither the message nor any state value holds the value.</summary>
    /// <param name="entry">The log entry.</param>
    /// <param name="value">The value that must not be logged.</param>
    public static void ShouldNotLog(this RecordedLog entry, string value)
    {
        entry.Message.Contains(value, StringComparison.Ordinal).ShouldBeFalse();
        entry.State.Any(state => state.Value?.ToString()?.Contains(value, StringComparison.Ordinal) == true).ShouldBeFalse();
    }

    /// <summary>Expects a state entry with the key and the text of the value.</summary>
    /// <param name="entry">The log entry.</param>
    /// <param name="key">The state key.</param>
    /// <param name="value">The text of the state value.</param>
    public static void ShouldHaveState(this RecordedLog entry, string key, string value) =>
        entry.State.ShouldContain(state => state.Key == key && state.Value?.ToString() == value);
}
