using System.Text.Json;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Repository;

[Trait(TestTraitNames.CategoryName, TestTraits.CommandLineCategory)]
public sealed class RoadmapReconciliationTests
{
    [Fact]
    public void Open_issue_reconciliation_manifest_preserves_exact_blocker_edge_invariants()
    {
        // Arrange
        using var reconciliationDocument = JsonDocument.Parse(RoadmapConfigSchemaTestFiles.ReadCheckedInReconciliation());

        // Act
        var root = reconciliationDocument.RootElement;
        var openIssueNumbers = root.GetProperty("directCanonicalPrimaries")
            .EnumerateArray()
            .Select(primary => primary.GetProperty("issue").GetInt32())
            .Concat(root.GetProperty("childrenOfCanonicalPrimaries").EnumerateArray().Select(issue => issue.GetInt32()))
            .Concat(root.GetProperty("unmappedStructuralRoots").EnumerateArray().Select(issue => issue.GetInt32()))
            .Concat(root.GetProperty("needsHuman").EnumerateArray().Select(issue => issue.GetInt32()))
            .ToHashSet();
        var rules = root.GetProperty("rules").EnumerateArray().Select(rule => rule.GetString() ?? string.Empty).ToArray();
        var snapshotDigest = root.GetProperty("snapshotDigest").GetString() ?? string.Empty;
        var edges = root.GetProperty("blockerEdges")
            .EnumerateArray()
            .Select(edge => (
                edge.GetProperty("blocker").GetInt32(),
                edge.GetProperty("blockerState").GetString() ?? string.Empty,
                edge.GetProperty("blocked").GetInt32(),
                edge.GetProperty("blockedState").GetString() ?? string.Empty))
            .ToArray();
        var expectedCount = root.GetProperty("integrity").GetProperty("expectedBlockerEdgeCount").GetInt32();
        var edgeKeys = edges.Select(edge => $"{edge.Item1}:{edge.Item2}:{edge.Item3}:{edge.Item4}").ToArray();
        var closedItemTransitionIssues = root.TryGetProperty("closedItemTransitions", out var closedItemTransitions)
            ? closedItemTransitions.EnumerateArray().Select(transition => transition.GetProperty("issue").GetInt32()).ToArray()
            : [];
        var closedEndpointIssueNumbers = edges
            .Where(edge => edge.Item2 == "CLOSED")
            .Select(edge => edge.Item1)
            .Concat(edges.Where(edge => edge.Item4 == "CLOSED").Select(edge => edge.Item3))
            .Concat(closedItemTransitionIssues)
            .ToHashSet();

        // Assert
        rules.ShouldContain("Only exact GitHub blocker relationships may become canonical blockedBy and blocks links.");
        snapshotDigest.Length.ShouldBe(64);
        root.GetProperty("integrity").GetProperty("dispositionsAreDisjoint").GetBoolean().ShouldBeTrue();
        root.GetProperty("integrity").GetProperty("dispositionsCoverSnapshot").GetBoolean().ShouldBeTrue();
        expectedCount.ShouldBe(edges.Length);
        edgeKeys.Distinct(StringComparer.Ordinal).Count().ShouldBe(edgeKeys.Length);
        foreach (var edge in edges)
        {
            edge.Item1.ShouldBeGreaterThan(0);
            edge.Item3.ShouldBeGreaterThan(0);
            edge.Item2.ShouldBeOneOf("OPEN", "CLOSED");
            edge.Item4.ShouldBeOneOf("OPEN", "CLOSED");
            if (edge.Item2 == "OPEN")
            {
                openIssueNumbers.Contains(edge.Item1).ShouldBeTrue();
            }
            else
            {
                closedEndpointIssueNumbers.Contains(edge.Item1).ShouldBeTrue();
            }

            if (edge.Item4 == "OPEN")
            {
                openIssueNumbers.Contains(edge.Item3).ShouldBeTrue();
            }
            else
            {
                closedEndpointIssueNumbers.Contains(edge.Item3).ShouldBeTrue();
            }
        }

        foreach (var transitionIssue in closedItemTransitionIssues)
        {
            closedEndpointIssueNumbers.Contains(transitionIssue).ShouldBeTrue();
        }
    }
}
