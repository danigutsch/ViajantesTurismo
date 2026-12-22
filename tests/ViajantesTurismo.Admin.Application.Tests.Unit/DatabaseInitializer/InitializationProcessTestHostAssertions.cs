namespace ViajantesTurismo.Admin.Application.Tests.Unit.DatabaseInitializer;

/// <summary>Asserts the shutdown outcome of an <see cref="InitializationProcessTestHost"/>.</summary>
internal static class InitializationProcessTestHostAssertions
{
    /// <summary>Asserts that the host was stopped and then disposed.</summary>
    public static void ShouldHaveStoppedAndDisposed(this InitializationProcessTestHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.StopCalled.ShouldBeTrue();
        host.DisposeCalled.ShouldBeTrue();
    }
}
