using System.Runtime.CompilerServices;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>A theory that runs on Unix hosts and is skipped on Windows.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class UnixTheoryAttribute : TheoryAttribute
{
    /// <summary>Creates the attribute; the compiler supplies the source location that xUnit reports.</summary>
    /// <param name="sourceFilePath">The test's source file.</param>
    /// <param name="sourceLineNumber">The test's source line.</param>
    public UnixTheoryAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        Skip = HostPlatform.UnixOnlySkipReason;
        SkipType = typeof(HostPlatform);
        SkipWhen = nameof(HostPlatform.IsWindows);
    }
}
