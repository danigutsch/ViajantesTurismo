using System.Text.Json;
using SharedKernel.Documentation;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraits.DocumentationCategory)]
public sealed class DocumentationSourceOfTruthTests
{
    [Fact]
    public void System_overview_should_retain_the_management_security_database_edges()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var configPath = Path.Combine(repositoryRoot, "docs", "architecture", "generated-diagrams.json");
        using var config = JsonDocument.Parse(File.ReadAllText(configPath));
        var systemOverview = config.RootElement.GetProperty("blocks")
            .EnumerateArray()
            .ShouldHaveSingleItem(block => block.GetProperty("name").GetString() == "system-overview");

        // Act
        var lines = systemOverview.GetProperty("lines")
            .EnumerateArray()
            .Select(line => line.GetString() ?? string.Empty)
            .ToArray();

        // Assert
        lines.ShouldContain("        securityDatabase[(Management security database)]");
        lines.ShouldContain("    managementWeb -- EF Core SQL and security state --> securityDatabase");
        lines.ShouldContain("    migration -- applies the Management security migrations --> securityDatabase");
        lines.ShouldContain("    securityDatabase --> databaseServer");
    }

    [Fact]
    public void Documentation_conformance_should_match_source_backed_facts()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");

        // Act
        var checkCount = DocumentationConformanceChecker.Check(
            repositoryRoot,
            "docs/architecture/documentation-conformance.json");

        // Assert
        checkCount.ShouldBe(6);
    }

    [Fact]
    public void API_request_shape_policy_should_be_canonical_and_linked()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var policyPath = Path.Combine(repositoryRoot, "docs", "API_REQUEST_SHAPES.md");
        var documentationIndex = File.ReadAllText(Path.Combine(repositoryRoot, "docs", "README.md"));

        // Act
        var policyExists = File.Exists(policyPath);

        // Assert
        policyExists.ShouldBeTrue("Expected docs/API_REQUEST_SHAPES.md to own the API request-shape policy.");
        var policy = File.ReadAllText(policyPath);
        documentationIndex.ShouldContain("[API request shape policy](API_REQUEST_SHAPES.md)", StringComparison.Ordinal);
        policy.ShouldContain("<!-- api-request-shape-policy:start -->", StringComparison.Ordinal);
        policy.ShouldContain("<!-- api-request-shape-policy:end -->", StringComparison.Ordinal);
    }

    [Fact]
    public void Artifact_reconciliation_runbook_links_to_the_sharedkernel_candidate_workflow()
    {
        // Arrange
        var repositoryRoot = RepositoryRoot.Locate("ViajantesTurismo.slnx");
        var policyPath = Path.Combine(repositoryRoot, "docs", "operations", "document-retention-and-legal-hold.md");

        // Act
        var policy = File.ReadAllText(policyPath);

        // Assert
        policy.ShouldContain("(../sharedkernel/development.md#stage-the-candidate)", StringComparison.Ordinal);
    }
}
