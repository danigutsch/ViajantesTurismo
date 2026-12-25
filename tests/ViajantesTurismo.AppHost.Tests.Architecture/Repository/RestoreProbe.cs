using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

/// <summary>Evaluates a probe project to read the package folder that restore uses.</summary>
internal static class RestoreProbe
{
    /// <summary>Returns the probe's <c>RestorePackagesPath</c> with <c>NUGET_PACKAGES</c> set to a value or removed.</summary>
    /// <param name="workspace">The workspace that holds <c>RestoreProbe.csproj</c>.</param>
    /// <param name="nugetPackages">The <c>NUGET_PACKAGES</c> value, or <see langword="null"/> to remove it.</param>
    /// <returns>The evaluated property, empty when restore falls back to NuGet's own default.</returns>
    public static async Task<string> PackagesPath(TemporaryWorkspace workspace, string? nugetPackages)
    {
        var result = await TestProcess.Run("dotnet", workspace.RootPath,
            ["msbuild", "RestoreProbe.csproj", "-getProperty:RestorePackagesPath", "-nologo"],
            TestContext.Current.CancellationToken,
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["NUGET_PACKAGES"] = nugetPackages,
                // WHY: with CLI diagnostics on, as in the CI test jobs, the SDK prints a telemetry line before the property value.
                ["DOTNET_CLI_CONTEXT_VERBOSE"] = "false",
            });
        result.ExitCode.ShouldBe(0, result.StandardOutput + result.StandardError);
        return result.StandardOutput.Trim();
    }
}
