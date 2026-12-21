namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Names what a test expects of the outcomes of a document route sweep.</summary>
internal static class DocumentRouteOutcomeAssertions
{
    /// <summary>
    /// Asserts that every route answered with the status, carried the no-store headers and echoed none of the markers.
    /// </summary>
    public static void ShouldAllBeRefusedWithoutDisclosure(
        this IReadOnlyList<DocumentRouteOutcome> outcomes, HttpStatusCode expected, params string[] markers)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        ArgumentNullException.ThrowIfNull(markers);

        outcomes.Count.ShouldBe(DocumentEndpointRouteCase.All.Count);
        outcomes.Where(outcome => outcome.StatusCode != expected)
            .Select(outcome => $"{outcome.Method} {outcome.Pattern}: {outcome.StatusCode}")
            .ShouldBeEmpty();
        outcomes.Where(outcome => !outcome.HasNoStoreHeaders)
            .Select(outcome => $"{outcome.Method} {outcome.Pattern}")
            .ShouldBeEmpty();
        foreach (var marker in markers)
        {
            outcomes.Where(outcome => outcome.Body.Contains(marker, StringComparison.Ordinal))
                .Select(outcome => $"{outcome.Method} {outcome.Pattern}")
                .ShouldBeEmpty();
        }
    }
}
