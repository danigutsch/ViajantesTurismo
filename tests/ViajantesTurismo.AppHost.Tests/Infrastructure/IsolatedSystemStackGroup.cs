namespace ViajantesTurismo.AppHost.Tests.Infrastructure;

/// <summary>
/// Groups the tests that need app-wide state of their own on the isolated System stack. They run one after another, in parallel
/// with every other collection, and the collection fixture stops the stack when the last of them finishes.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IsolatedSystemStackGroup : ICollectionFixture<IsolatedSystemStackFixture>
{
    /// <summary>Gets the name of the isolated System stack collection.</summary>
    public const string Name = "Isolated System stack";
}
