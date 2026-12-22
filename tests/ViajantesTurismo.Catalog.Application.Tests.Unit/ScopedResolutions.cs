namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>One service resolved from two separate scopes of the same provider.</summary>
/// <typeparam name="TService">Service type that was resolved.</typeparam>
/// <param name="First">Instance resolved in the first scope.</param>
/// <param name="Second">Instance resolved in the second scope.</param>
internal sealed record ScopedResolutions<TService>(TService First, TService Second)
    where TService : class
{
    /// <summary>Asserts both scopes received the same instance.</summary>
    public void ShouldBeShared()
    {
        Second.ShouldBeSameAs(First);
    }
}
