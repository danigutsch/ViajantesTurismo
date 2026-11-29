namespace ViajantesTurismo.HostedTests.Admin.Infrastructure;

/// <summary>
/// Groups the tests that start the Admin runtime workers inside the test process. The workers' drains publish through the static
/// <c>SharedKernel.Scheduling</c> meter, whose batch-age gauge reports every running drain of a service name in the process as one
/// series. A test that reads that gauge would otherwise also read the workers of a test running in parallel. The tests of this
/// collection run one after another, in parallel with every other collection.
/// </summary>
/// <remarks>
/// .NET documents that tests of code with a shared static <c>Meter</c> must not run in parallel, because a collector in one test
/// observes the measurements of the others:
/// https://learn.microsoft.com/dotnet/core/diagnostics/metrics-instrumentation#test-custom-metrics.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class InProcessAdminWorkersGroup
{
    /// <summary>Gets the name of the in-process Admin worker collection.</summary>
    public const string Name = "In-process Admin workers";

    /// <summary>Refuses to compose the Admin runtime workers for a test outside this collection.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the current test belongs to another collection.</exception>
    internal static void EnsureCurrentTestBelongs()
    {
        if (TestContext.Current.TestCollection?.TestCollectionDisplayName != Name)
        {
            throw new InvalidOperationException(
                $"Admin runtime workers publish process-wide scheduling telemetry; start them in-process only in the '{Name}' collection.");
        }
    }
}
