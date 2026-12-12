namespace ViajantesTurismo.AppHost.Tests.Infrastructure;

/// <summary>
/// Owns the isolated System stack for its collection: the stack starts when a test of the collection first demands it and stops,
/// with its databases, when the collection finishes. Tests of other collections share the Admin and System stacks instead.
/// </summary>
/// <param name="shared">The assembly fixture that starts and stops the stack.</param>
public sealed class IsolatedSystemStackFixture(HostedTestFixture shared) : IAsyncLifetime
{
    /// <summary>Starts nothing: the first test that needs the stack starts it.</summary>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Stops the stack once the last test of the collection has finished.</summary>
    public async ValueTask DisposeAsync() => await shared.StopApplication(HostedTestFixture.IsolatedSystemStack);
}
