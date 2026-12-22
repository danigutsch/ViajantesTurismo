using System.Text.Json;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>The problem-details body of a rejected Catalog response, with named expectations for its detail, code and field errors.</summary>
internal sealed class CatalogProblem
{
    private readonly JsonElement _body;

    private CatalogProblem(JsonElement body) => _body = body;

    /// <summary>Reads the problem-details body of a response.</summary>
    public static async Task<CatalogProblem> Read(HttpResponseMessage response, CancellationToken ct) =>
        new(await response.Content.ReadFromJsonAsync<JsonElement>(ct));

    /// <summary>Expects the problem to carry the given human-readable detail.</summary>
    public void ShouldHaveDetail(string expected) => _body.GetProperty("detail").GetString().ShouldBe(expected);

    /// <summary>Expects the problem to carry the given machine-readable code.</summary>
    public void ShouldHaveCode(string expected) => _body.GetProperty("code").GetString().ShouldBe(expected);

    /// <summary>Expects the first error of a field to be the given message.</summary>
    public void ShouldHaveFieldError(string field, string expectedMessage) =>
        _body.GetProperty("errors").GetProperty(field)[0].GetString().ShouldBe(expectedMessage);

    /// <summary>Expects the first error of a field to contain the given text.</summary>
    public void ShouldHaveFieldErrorContaining(string field, string expectedText) =>
        _body.GetProperty("errors").GetProperty(field)[0].GetString().ShouldNotBeNull().ShouldContain(expectedText, StringComparison.Ordinal);

    /// <summary>Expects a field to carry the given number of errors.</summary>
    public void ShouldHaveFieldErrorCount(string field, int expectedCount) =>
        _body.GetProperty("errors").GetProperty(field).GetArrayLength().ShouldBe(expectedCount);

    /// <summary>Expects the problem to name at least one invalid field.</summary>
    public void ShouldHaveErrors() => _body.GetProperty("errors").EnumerateObject().ShouldNotBeEmpty();
}
