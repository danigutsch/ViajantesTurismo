using System.Net;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Integration)]
public sealed class DocumentPreviewEndpointTests
{
    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    public async Task A_denied_document_preview_disables_response_storage(string role, HttpStatusCode expectedStatusCode)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var documentsApiClient = new FakeDocumentsApiClient();
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);

        // Act
        using var response = await client.GetAsync(new Uri($"/documents/{Guid.CreateVersion7()}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
        documentsApiClient.DocumentLookupCount.ShouldBe(0);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
