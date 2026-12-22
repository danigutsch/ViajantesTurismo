using System.Globalization;
using System.Text.Json;
using SharedKernel.IntegrationTesting;
using SharedKernel.Testing;
using Xunit.Sdk;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Unit)]
public sealed class HostedTestAttemptDiagnosticsTests
{
    [Fact]
    public async Task Records_bounded_attempt_evidence_without_theory_input_or_test_output()
    {
        // Arrange
        const string privateMarker = "synthetic-theory-input";
        const string method = "Runs_a_sample_scenario";
        var testClass = new string('C', 300);
        var startedUtc = DateTimeOffset.UnixEpoch;
        var messages = new HostedTestAttemptMessages(privateMarker, testClass, method, startedUtc);
        await using var workspace = TestWorkspace.Create("vt-test-attempt-diagnostics");
        var directory = workspace.Folder("attempts");
        var reporter = new HostedTestAttemptDiagnostics(NullMessageSink.Instance, directory);

        // Act
        reporter.OnMessage(messages.CaseStarting());
        for (var index = 0; index < 12; index++)
        {
            var testId = index.ToString(CultureInfo.InvariantCulture);
            reporter.OnMessage(messages.TestStarting(testId, startedEarly: index == 0));
            if (index == 1)
            {
                reporter.OnMessage(messages.CleanupFailure(testId));
            }
            else if (index > 1)
            {
                reporter.OnMessage(messages.Failed(testId));
            }

            reporter.OnMessage(messages.Finished(testId));
        }

        // Assert
        var records = Directory.GetFiles(directory, "*.json");
        records.Length.ShouldBe(11);
        var truncation = Path.Combine(directory, "truncation.json");
        records.ShouldContain(truncation);
        var attemptIds = new HashSet<string>(StringComparer.Ordinal);
        var cleanupCount = 0;
        foreach (var record in records.Where(path => !string.Equals(path, truncation, StringComparison.Ordinal)))
        {
            var json = await File.ReadAllTextAsync(record, TestContext.Current.CancellationToken);
            json.ShouldNotContain(privateMarker, StringComparison.Ordinal);
            using var parsed = JsonDocument.Parse(json);
            var attempt = parsed.RootElement;
            var id = attempt.GetProperty("attemptId").GetString().ShouldNotBeNull();
            Guid.TryParseExact(id, "N", out _).ShouldBeTrue();
            id.ShouldBe(Path.GetFileNameWithoutExtension(record));
            attemptIds.Add(id).ShouldBeTrue();
            attempt.GetProperty("testClass").GetString().ShouldBe(testClass[..256]);
            attempt.GetProperty("testMethod").GetString().ShouldBe(method);
            attempt.GetProperty("startedUtc").GetDateTimeOffset().ShouldBe(startedUtc);
            attempt.GetProperty("outcome").GetString().ShouldBe("failed");
            if (attempt.GetProperty("cleanupFailed").GetBoolean())
            {
                cleanupCount++;
            }
        }

        cleanupCount.ShouldBe(1);
    }
}
