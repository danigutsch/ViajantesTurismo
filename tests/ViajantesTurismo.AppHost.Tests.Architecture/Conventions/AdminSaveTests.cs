using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Tests that every Admin save reports a lost race as a conflict, because a plain save reports it as a server error.</summary>
public sealed partial class AdminSaveTests
{
    [Fact]
    public void Every_admin_store_saves_through_the_one_save_that_names_lost_races()
    {
        // Arrange
        var sources = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src");
        var files = Directory.EnumerateDirectories(sources, "ViajantesTurismo.Admin.*")
            .Append(Path.Combine(sources, "ViajantesTurismo.DatabaseInitializer"))
            .SelectMany(static project => Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
            .Where(static file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        // Act
        var saves = files.SelectMany(static file => SaveCall().Matches(File.ReadAllText(file)).Select(call => $"{Path.GetFileName(file)}: {call.Groups["method"].Value}"))
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        saves.ShouldBe(
            ["AdminReadDbContext.cs: SaveChanges", "AdminReadDbContext.cs: SaveChangesAsync", "AdminWriteDbContext.cs: SaveChangesTranslatingConflicts"],
            "Save through IUnitOfWork.SaveEntities. The read context only refuses to save.");
    }

    [GeneratedRegex(@"\b(?<method>SaveChanges\w*)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex SaveCall();
}
