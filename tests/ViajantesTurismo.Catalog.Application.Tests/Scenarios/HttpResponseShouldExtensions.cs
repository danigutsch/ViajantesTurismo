using Microsoft.AspNetCore.Http;

namespace ViajantesTurismo.Catalog.Application.Tests.Scenarios;

/// <summary>Named expectations on the responses of the Catalog API.</summary>
public static class HttpResponseShouldExtensions
{
    /// <summary>Verifies that a response arrived with <paramref name="expected"/> and returns it.</summary>
    public static HttpResponseMessage ShouldHaveStatus(this HttpResponseMessage? actual, HttpStatusCode expected)
    {
        var response = actual.ShouldNotBeNull();
        response.StatusCode.ShouldBe(expected);
        return response;
    }

    /// <summary>Verifies a bad request whose validation problem names <paramref name="field"/>.</summary>
    public static async Task ShouldReportInvalidField(this HttpResponseMessage? actual, string field)
    {
        var problem = await actual.ShouldHaveStatus(HttpStatusCode.BadRequest)
            .Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull().Errors.Keys.ShouldContain(field);
    }
}
