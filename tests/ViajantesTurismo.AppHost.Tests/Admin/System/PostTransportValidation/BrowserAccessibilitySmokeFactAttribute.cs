using System.Runtime.CompilerServices;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PostTransportValidation;

/// <summary>A fact that runs only when the WCAG browser engine bundle is configured, and is skipped with setup guidance otherwise.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class BrowserAccessibilitySmokeFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute; the compiler supplies the source location that xUnit reports.</summary>
    /// <param name="sourceFilePath">The test's source file.</param>
    /// <param name="sourceLineNumber">The test's source line.</param>
    public BrowserAccessibilitySmokeFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        Skip = BrowserAccessibilitySmokeAsset.EngineSetup;
        SkipType = typeof(BrowserAccessibilitySmokeAsset);
        SkipUnless = nameof(BrowserAccessibilitySmokeAsset.IsConfigured);
    }
}
