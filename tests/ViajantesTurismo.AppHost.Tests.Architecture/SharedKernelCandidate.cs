using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Architecture;

/// <summary>Reads the committed SharedKernel candidate pin.</summary>
internal static class SharedKernelCandidate
{
    /// <summary>Reads the library revision that the pin names.</summary>
    public static string? Revision()
    {
        var file = RepositoryFile.At(".config", "sharedkernel-candidate.json");
        using var pin = JsonDocument.Parse(file.Read());
        return pin.RootElement.GetProperty("libraryRevision").GetString();
    }
}
