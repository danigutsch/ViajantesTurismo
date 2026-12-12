using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Integration)]
public sealed class DispositionHistoryExportEndpointTests
{
    private const string ExportPath = "/operations/disposition-history/export";
    private const string Export = """{"format":"viajantes-turismo.document-disposition-history","formatVersion":2,"entries":[]}""";
    private const string PrivateDetail = "synthetic-private-export-detail";

    [Theory]
    [InlineData("", "/api/v1/operations/disposition-history/export")]
    [InlineData(" 2026-11-30T09:00:00Z ", "/api/v1/operations/disposition-history/export?since=2026-11-30T09%3A00%3A00.0000000%2B00%3A00")]
    public async Task An_admin_downloads_the_export_as_a_private_attachment(string since, string expectedUpstream)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var transport = new RecordingHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Export, Encoding.UTF8, "application/json") };
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
            {
                FileName = "document-disposition-history-20261130T090000Z.json",
            };
            return response;
        });
        using var admin = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(admin));
        using var browser = host.GetTestClient();
        using var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(browser, ExportPath, ct);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", since)]);

        // Act
        using var response = await browser.SendAsync(request, ct);
        var content = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/json");
        var attachment = response.Content.Headers.ContentDisposition.ShouldNotBeNull();
        attachment.DispositionType.ShouldBe("attachment");
        attachment.FileNameStar.ShouldBe("document-disposition-history-20261130T090000Z.json");
        content.ShouldBe(Export);
        var upstream = transport.Requests.ShouldHaveSingleItem();
        upstream.Method.ShouldBe(HttpMethod.Post);
        upstream.PathAndQuery.ShouldBe(expectedUpstream);
    }

    [Theory]
    [InlineData("Admin", false, HttpStatusCode.BadRequest)]
    [InlineData("Operator", true, HttpStatusCode.Forbidden)]
    [InlineData("OperationsScheduleController", true, HttpStatusCode.Forbidden)]
    [InlineData("anonymous", true, HttpStatusCode.Unauthorized)]
    public async Task The_export_needs_the_admin_role_and_an_antiforgery_token(string role, bool withToken, HttpStatusCode expected)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(Export, HttpStatusCode.OK));
        using var admin = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(admin));
        using var browser = host.GetTestClient();
        using var request = withToken
            ? await ManagementWebEndpointTestHost.CreateAntiforgeryPost(browser, ExportPath, ct)
            : new HttpRequestMessage(HttpMethod.Post, ExportPath);
        request.Headers.Add("X-Test-Role", role);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", string.Empty)]);

        // Act
        using var response = await browser.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(expected);
        transport.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "refused-since")]
    [InlineData(HttpStatusCode.Conflict, "conflict")]
    [InlineData(HttpStatusCode.Unauthorized, "denied")]
    [InlineData(HttpStatusCode.Forbidden, "denied")]
    [InlineData(HttpStatusCode.TooManyRequests, "busy")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "unavailable")]
    [InlineData(HttpStatusCode.InternalServerError, "unavailable")]
    public async Task A_refused_export_returns_the_browser_to_the_page_with_a_reason_code_only(HttpStatusCode status, string code)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(
            status == HttpStatusCode.BadRequest
                ? $$$"""{"title":"One or more validation errors occurred.","status":400,"errors":{"since":["{{{PrivateDetail}}}"]}}"""
                : $$"""{"detail":"{{PrivateDetail}}"}""",
            status));
        using var admin = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(admin));
        using var browser = host.GetTestClient();
        using var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(browser, ExportPath, ct);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", string.Empty)]);

        // Act
        using var response = await browser.SendAsync(request, ct);
        var content = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/operations/disposition-history?export={code}");
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        content.ShouldNotContain(PrivateDetail, StringComparison.Ordinal);
        response.Content.Headers.ContentDisposition.ShouldBeNull();
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("2026-11-30T09:00:00-03:00")]
    [InlineData("2026-11-30T09:00:00Z\r\nX-Injected: 1")]
    public async Task A_start_that_is_not_a_UTC_instant_never_reaches_the_API(string since)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(Export, HttpStatusCode.OK));
        using var admin = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(admin));
        using var browser = host.GetTestClient();
        using var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(browser, ExportPath, ct);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", since)]);

        // Act
        using var response = await browser.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe("/operations/disposition-history?export=invalid-since");
        transport.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_session_without_a_user_token_is_told_the_export_is_denied()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var transport = new RecordingHttpMessageHandler(_ => throw new UserTokenUnavailableException());
        using var admin = new HttpClient(transport) { BaseAddress = new Uri("https://admin.example.test") };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(admin));
        using var browser = host.GetTestClient();
        using var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(browser, ExportPath, ct);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", string.Empty)]);

        // Act
        using var response = await browser.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe("/operations/disposition-history?export=denied");
    }
}
