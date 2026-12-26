namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Reads the SharedKernel references that the repository workflows pin.</summary>
internal static class SharedKernelWorkflowReferences
{
    /// <summary>Lists the workflow files under <c>.github</c>.</summary>
    internal static string[] WorkflowFiles(string root) =>
        [.. Directory.EnumerateFiles(Path.Combine(root, ".github", "workflows"), "*.yml")];

    /// <summary>Lists each <c>uses:</c> reference to the SharedKernel repository with its pinned revision.</summary>
    internal static (string Path, string Revision)[] SharedKernelReferences(string root) =>
        [.. WorkflowFiles(root)
            .SelectMany(File.ReadLines)
            .Select(static line => line.Trim().TrimStart('-', ' '))
            .Where(static line => line.StartsWith("uses: danigutsch/PandaBear.SharedKernel/", StringComparison.OrdinalIgnoreCase))
            .Select(static line => line["uses: ".Length..].Split('@'))
            .Select(static parts => (parts[0], parts[1].Split(' ')[0]))];
}
