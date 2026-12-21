namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about rejected requests.</summary>
internal static class HttpResponseValidationShouldExtensions
{
    /// <summary>Verifies that the request was rejected with a validation problem naming each of the fields.</summary>
    public static async Task ShouldRejectFields(this HttpResponseMessage response, params string[] fields)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);
        _ = problem.ShouldNotBeNull();
        foreach (var field in fields)
        {
            problem.Errors.Keys.ShouldContain(field);
        }
    }
}
