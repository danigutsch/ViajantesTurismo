using System.Text.Json;
using System.Text.Json.Nodes;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Loads the golden fixtures and the reference baseline and builds candidate evidence that differs from the baseline in one named way.</summary>
internal sealed class MediaAccessibilityEvaluationScenario : IDisposable
{
    private readonly JsonDocument fixtures;
    private readonly JsonDocument baseline;

    /// <summary>Loads <c>golden.json</c> and <c>baseline.json</c> from the copied fixture directory.</summary>
    public MediaAccessibilityEvaluationScenario()
    {
        FixtureDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "media-accessibility");
        fixtures = JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureDirectory, "golden.json")));
        baseline = JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureDirectory, "baseline.json")));
    }

    /// <summary>Gets the directory that holds the fixture files and images.</summary>
    public string FixtureDirectory
    {
        get;
    }

    /// <summary>Gets the golden fixtures.</summary>
    public JsonElement Fixtures => fixtures.RootElement;

    /// <summary>Gets the reference baseline.</summary>
    public JsonElement Baseline => baseline.RootElement;

    /// <summary>Returns the position of the golden case in fixture order.</summary>
    /// <param name="caseId">The identifier of the golden case.</param>
    public int IndexOfCase(string caseId)
    {
        var casesInFixtureOrder = Fixtures.GetProperty("cases").EnumerateArray().ToArray();

        return Array.FindIndex(casesInFixtureOrder, row => row.GetProperty("id").GetString() == caseId);
    }

    /// <summary>Creates evidence equal to the baseline except that it lacks the top-level provenance field.</summary>
    /// <param name="field">The provenance field to remove.</param>
    public JsonDocument CandidateWithoutProvenanceField(string field) => Candidate(candidate => candidate.AsObject().Remove(field));

    /// <summary>Creates evidence equal to the baseline except that the first case scores the dimension as given.</summary>
    /// <param name="dimension">The rubric dimension.</param>
    /// <param name="score">The score to record.</param>
    public JsonDocument CandidateWithFirstCaseScore(string dimension, int score) => Candidate(candidate =>
    {
        var cases = candidate["cases"];
        cases.ShouldNotBeNull();
        var first = cases[0];
        first.ShouldNotBeNull();
        var scores = first["scores"];
        scores.ShouldNotBeNull();
        scores[dimension] = score;
    });

    /// <summary>Creates evidence equal to the baseline except that the first case has the alternative text.</summary>
    /// <param name="altText">The generated alternative text.</param>
    public JsonDocument CandidateWithFirstCaseAltText(string altText) => Candidate(candidate =>
    {
        var cases = candidate["cases"];
        cases.ShouldNotBeNull();
        var first = cases[0];
        first.ShouldNotBeNull();
        first["alt_text"] = altText;
    });

    /// <summary>Creates evidence equal to the baseline except that the <c>coast-pt-BR</c> case has the alternative text.</summary>
    /// <param name="altText">The generated alternative text.</param>
    public JsonDocument CandidateWithCoastAltText(string altText) => Candidate(candidate =>
    {
        var cases = candidate["cases"];
        cases.ShouldNotBeNull();
        var coast = cases.AsArray().Where(row => row?["id"]?.GetValue<string>() == "coast-pt-BR").ShouldHaveSingleItem();
        coast.ShouldNotBeNull();
        coast["alt_text"] = altText;
    });

    /// <inheritdoc />
    public void Dispose()
    {
        baseline.Dispose();
        fixtures.Dispose();
    }

    private JsonDocument Candidate(Action<JsonNode> change)
    {
        var candidate = JsonNode.Parse(Baseline.GetRawText());
        candidate.ShouldNotBeNull();
        change(candidate);

        return JsonDocument.Parse(candidate.ToJsonString());
    }
}
