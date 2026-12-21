namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about a response that refuses a visitor who has used up an allowance.</summary>
internal static class HttpResponseRateLimitShouldExtensions
{
    /// <summary>Verifies that the response is a not-stored refusal that tells the visitor to wait.</summary>
    public static void ShouldBeRefusedWithRetryDelay(this HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.ShouldNotBeStored();
        var retryDelay = response.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldNotBeNull();
        retryDelay.ShouldBeGreaterThan(TimeSpan.Zero);
    }
}
