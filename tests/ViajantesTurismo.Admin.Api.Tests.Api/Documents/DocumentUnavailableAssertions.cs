using SharedKernel.Results.AspNet;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Names what a test expects of a document request the host refused as unavailable.</summary>
internal static class DocumentUnavailableAssertions
{
    /// <summary>
    /// Asserts that the response is a service-unavailable refusal whose body carries the generic unavailable detail
    /// and does not disclose the revision failure behind it.
    /// </summary>
    /// <param name="response">The refusal.</param>
    /// <param name="body">The text of the refusal's body.</param>
    public static void ShouldBeUnavailableWithoutDisclosure(this HttpResponseMessage response, string body)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body.Contains(ResultHttpExtensions.ServiceUnavailableDetail, StringComparison.Ordinal).ShouldBeTrue();
        body.Contains("The document revision is invalid.", StringComparison.Ordinal).ShouldBeFalse();
    }
}
