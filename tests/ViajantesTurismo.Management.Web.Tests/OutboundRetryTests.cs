using System.Net;
using SharedKernel.Testing;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using TestContext = Xunit.TestContext;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Covers that Management Web sends a write once, so that only the person at the form decides to send it again.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class OutboundRetryTests
{
    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task A_write_that_the_API_cannot_answer_is_not_sent_again(string method)
    {
        // Arrange
        using var api = new RecordingHttpMessageHandler(HttpStatusCode.ServiceUnavailable);
        await using var host = new ProductionManagementWebTestHost("management.test", outbound: api);
        using var client = host.CreateOutboundClient(new Uri("https://api.test"));
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri("/api/v1/tours", UriKind.Relative));

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        api.Requests.ShouldHaveCount(1);
    }
}
