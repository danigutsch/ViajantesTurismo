using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

public sealed class UnpublishedTerminologyTests
{
    private const string TermListPath = ".config/unpublished-terminology.txt";

    // Remove this test and its term list in the first application publication PR; the terms only matter while the
    // repository is unpublished.
    [Fact]
    public async Task Repository_files_avoid_unpublished_compatibility_terminology()
    {
        // Arrange
        var root = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var cancellationToken = TestContext.Current.CancellationToken;
        var terms = await File.ReadAllLinesAsync(Path.Combine(root, TermListPath), cancellationToken);
        terms.ShouldNotBeEmpty();
        terms.ShouldAllSatisfy(static term => string.IsNullOrWhiteSpace(term).ShouldBeFalse());

        // Act
        var result = await TestGit.TryRun(root,
            [
                "grep", "--untracked", "--line-number", "--only-matching", "-I", "--ignore-case", "--fixed-strings",
                "-f", TermListPath, "--", ".", $":(exclude){TermListPath}",
            ],
            cancellationToken);

        // Assert
        result.ExitCode.ShouldBe(1, $"Review the publication terminology findings or Git error.\n{result.StandardOutput}{result.StandardError}");
    }
}
