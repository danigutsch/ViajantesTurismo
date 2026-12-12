using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.AspNetCore.Authentication.Bff;
using Polly.Timeout;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Integration)]
public sealed class DocumentArtifactProxyEndpointTests
{
    [Fact]
    public async Task Document_artifact_proxy_relays_HTML_with_private_delivery_headers_for_admin()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        const string expectedHtml = "<html>contract</html>";
        const string prefix = "outside:";
        var backing = Encoding.UTF8.GetBytes(prefix + expectedHtml + ":outside");
        var artifact = new DocumentArtifactResponse(backing.AsMemory(prefix.Length, expectedHtml.Length), $"{documentId:N}.html");
        var documentsApiClient = new FakeDocumentsApiClient { Artifact = artifact };
        object? endpointResult = null;
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient,
            observeEndpointResult: result => endpointResult = result);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{documentId}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Pragma.ShouldContain(header => string.Equals(header.Name, "no-cache", StringComparison.OrdinalIgnoreCase));
        response.Content.Headers.GetValues("Expires").ShouldBe(["Thu, 01 Jan 1970 00:00:00 GMT"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["default-src 'none'; sandbox"]);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/html");
        response.Content.Headers.ContentDisposition.ShouldNotBeNull().FileNameStar.ShouldBe($"{documentId:N}.html");
        response.Content.Headers.ContentLength.ShouldBe(artifact.Content.Length);
        html.ShouldBe(expectedHtml);
        var attachment = endpointResult.ShouldBeOfType<FileContentHttpResult>();
        attachment.FileContents.Equals(artifact.Content).ShouldBeTrue();
    }

    [Fact]
    public async Task Document_artifact_proxy_rejects_authenticated_non_admin_callers()
    {
        // Arrange
        var documentsApiClient = new FakeDocumentsApiClient
        {
            Artifact = new DocumentArtifactResponse("<html>contract</html>"u8.ToArray(), "document.html")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Operator");

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    public async Task Denied_document_download_disables_response_storage_without_fetching_an_artifact(
        string role,
        HttpStatusCode expectedStatusCode)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var downloadCalls = 0;
        var documentsApiClient = new FakeDocumentsApiClient
        {
            DownloadArtifactHandler = (_, _) =>
            {
                Interlocked.Increment(ref downloadCalls);
                return Task.FromResult<DocumentArtifactResponse?>(null);
            },
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);

        // Act
        using var response = await client.GetAsync(new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
        downloadCalls.ShouldBe(0);
        response.Content.Headers.ContentDisposition.ShouldBeNull();
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Pragma.ShouldContain(header => string.Equals(header.Name, "no-cache", StringComparison.OrdinalIgnoreCase));
        response.Content.Headers.GetValues("Expires").ShouldBe(["Thu, 01 Jan 1970 00:00:00 GMT"]);
    }

    [Fact]
    public async Task Document_artifact_proxy_preserves_downstream_conflict()
    {
        // Arrange
        var documentsApiClient = new FakeDocumentsApiClient
        {
            DownloadArtifactHandler = (_, _) => Task.FromException<DocumentArtifactResponse?>(
                new HttpRequestException("Artifact unavailable.", null, HttpStatusCode.Conflict))
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Document_artifact_proxy_maps_upstream_timeout_to_gateway_timeout()
    {
        // Arrange
        var documentsApiClient = new FakeDocumentsApiClient
        {
            DownloadArtifactHandler = (_, _) => Task.FromException<DocumentArtifactResponse?>(
                new TimeoutRejectedException())
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Document_artifact_proxy_maps_upstream_cancellation_without_swallowing_request_cancellation()
    {
        // Arrange
        var documentsApiClient = new FakeDocumentsApiClient
        {
            DownloadArtifactHandler = (_, _) => Task.FromException<DocumentArtifactResponse?>(
                new OperationCanceledException("Upstream request timed out."))
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();

        // Act
        using var timeoutResponse = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        timeoutResponse.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        timeoutResponse.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

        // Arrange
        var requestEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.DownloadArtifactHandler = async (_, ct) =>
        {
            requestEntered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return null;
        };
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var request = client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            requestCancellation.Token);
        await requestEntered.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> awaitRequest = async () => _ = await request;

        // Assert
        _ = await awaitRequest.ShouldThrow<TaskCanceledException>();
    }

    [Fact]
    public async Task Document_artifact_proxy_returns_not_found_when_the_artifact_is_missing()
    {
        // Arrange
        var documentsApiClient = new FakeDocumentsApiClient();
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.Location.ShouldBeNull();
        response.Content.Headers.ContentDisposition.ShouldBeNull();
    }

    [Theory]
    [InlineData("request")]
    [InlineData("invalid-response")]
    [InlineData("token-unavailable")]
    public async Task Document_artifact_proxy_maps_upstream_failures_to_safe_bad_gateway(string failureType)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(failureType);
        var documentsApiClient = new FakeDocumentsApiClient
        {
            DownloadArtifactHandler = (_, _) => Task.FromException<DocumentArtifactResponse?>(failureType switch
            {
                "request" => new HttpRequestException("Downstream unavailable."),
                "invalid-response" => new InvalidOperationException("Unsafe upstream filename."),
                "token-unavailable" => new UserTokenUnavailableException("Unsafe token detail."),
                _ => throw new InvalidOperationException("Unsupported failure type.")
            })
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        body.ShouldContain("The document artifact could not be retrieved.", StringComparison.Ordinal);
        body.ShouldNotContain("Downstream unavailable.", StringComparison.Ordinal);
        body.ShouldNotContain("Unsafe upstream filename.", StringComparison.Ordinal);
        body.ShouldNotContain("Unsafe token detail.", StringComparison.Ordinal);
        response.Content.Headers.ContentDisposition.ShouldBeNull();
    }

    [Fact]
    public async Task Document_artifact_proxy_ignores_range_requests_and_returns_the_complete_attachment()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        const string expectedHtml = "<html>complete contract</html>";
        var documentsApiClient = new FakeDocumentsApiClient
        {
            Artifact = new DocumentArtifactResponse(
                "<html>complete contract</html>"u8.ToArray(),
                $"{documentId:N}.html")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            documentsApiClient: documentsApiClient);
        using var client = host.GetTestClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri($"/documents/{documentId}/download", UriKind.Relative));
        request.Headers.Range = new RangeHeaderValue(0, 3);

        // Act
        using var response = await client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentRange.ShouldBeNull();
        response.Headers.AcceptRanges.ShouldBeEmpty();
        response.Content.Headers.ContentDisposition.ShouldNotBeNull().DispositionType.ShouldBe("attachment");
        html.ShouldBe(expectedHtml);
    }
}
