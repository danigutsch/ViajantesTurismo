namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>Reports facts about the operating system hosting the test run.</summary>
internal static class HostPlatform
{
    /// <summary>The reason reported for a test that runs only on Unix hosts.</summary>
    public const string UnixOnlySkipReason = "SDK bootstrap fixtures run on Unix CI hosts.";

    /// <summary>Gets a value indicating whether the tests are running on Windows.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();
}
