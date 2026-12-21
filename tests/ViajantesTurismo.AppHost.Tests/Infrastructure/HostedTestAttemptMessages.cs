using Xunit.Sdk;
using Xunit.v3;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure;

/// <summary>
/// Builds the xUnit messages of one test case whose every text field carries a private marker, so a test can prove that
/// none of it reaches the recorded attempt evidence.
/// </summary>
internal sealed class HostedTestAttemptMessages(string privateMarker, string testClass, string method, DateTimeOffset startedUtc)
{
    private const string AssemblyId = "assembly";
    private const string CollectionId = "collection";
    private const string ClassId = "class";
    private const string MethodId = "method";
    private const string CaseId = "case";
    private readonly DateTimeOffset _finishedUtc = startedUtc.AddSeconds(1);
    private readonly Dictionary<string, IReadOnlyCollection<string>> _traits = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TestAttachment> _attachments = new(StringComparer.Ordinal);

    /// <summary>Creates the message that starts the test case.</summary>
    public TestCaseStarting CaseStarting() => new()
    {
        AssemblyUniqueID = AssemblyId,
        TestCollectionUniqueID = CollectionId,
        TestClassUniqueID = ClassId,
        TestMethodUniqueID = MethodId,
        TestCaseUniqueID = CaseId,
        StartTime = startedUtc,
        Explicit = false,
        SkipReason = null,
        SourceFilePath = null,
        SourceLineNumber = null,
        TestClassMetadataToken = null,
        TestClassName = testClass,
        TestClassNamespace = null,
        TestClassSimpleName = testClass,
        TestMethodArity = null,
        TestMethodMetadataToken = null,
        TestMethodName = method,
        TestMethodParameterTypesVSTest = null,
        TestMethodReturnTypeVSTest = null,
        TestCaseDisplayName = privateMarker,
        Traits = _traits,
    };

    /// <summary>Creates the message that starts test <paramref name="testId" /> one second before the case when <paramref name="startedEarly" /> is set.</summary>
    public TestStarting TestStarting(string testId, bool startedEarly) => new()
    {
        AssemblyUniqueID = AssemblyId,
        TestCollectionUniqueID = CollectionId,
        TestClassUniqueID = ClassId,
        TestMethodUniqueID = MethodId,
        TestCaseUniqueID = CaseId,
        TestUniqueID = testId,
        TestDisplayName = privateMarker,
        TestLabel = privateMarker,
        StartTime = startedEarly ? startedUtc.AddSeconds(-1) : startedUtc,
        Explicit = false,
        Timeout = 0,
        Traits = _traits,
    };

    /// <summary>Creates the message that reports a cleanup failure of test <paramref name="testId" />.</summary>
    public TestCleanupFailure CleanupFailure(string testId) => new()
    {
        AssemblyUniqueID = AssemblyId,
        TestCollectionUniqueID = CollectionId,
        TestClassUniqueID = ClassId,
        TestMethodUniqueID = MethodId,
        TestCaseUniqueID = CaseId,
        TestUniqueID = testId,
        ExceptionTypes = [nameof(InvalidOperationException)],
        ExceptionParentIndices = [-1],
        Messages = [privateMarker],
        StackTraces = [privateMarker],
    };

    /// <summary>Creates the message that reports an assertion failure of test <paramref name="testId" />.</summary>
    public TestFailed Failed(string testId) => new()
    {
        AssemblyUniqueID = AssemblyId,
        TestCollectionUniqueID = CollectionId,
        TestClassUniqueID = ClassId,
        TestMethodUniqueID = MethodId,
        TestCaseUniqueID = CaseId,
        TestUniqueID = testId,
        Cause = FailureCause.Assertion,
        ExecutionTime = 1,
        FinishTime = _finishedUtc,
        Output = privateMarker,
        Warnings = [privateMarker],
        ExceptionTypes = [nameof(InvalidOperationException)],
        ExceptionParentIndices = [-1],
        Messages = [privateMarker],
        StackTraces = [privateMarker],
    };

    /// <summary>Creates the message that finishes test <paramref name="testId" />.</summary>
    public TestFinished Finished(string testId) => new()
    {
        AssemblyUniqueID = AssemblyId,
        TestCollectionUniqueID = CollectionId,
        TestClassUniqueID = ClassId,
        TestMethodUniqueID = MethodId,
        TestCaseUniqueID = CaseId,
        TestUniqueID = testId,
        FinishTime = _finishedUtc,
        Output = privateMarker,
        Warnings = [privateMarker],
        ExecutionTime = 1,
        Attachments = _attachments,
    };
}
