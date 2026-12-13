using System.Text.Json;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>
/// Verifies the authorization boundary between management and public Catalog endpoints.
/// </summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class CatalogApiAuthorizationTests
{
    [Theory]
    [InlineData("/api/v1/catalog/tours/page")]
    [InlineData("/API/V1/CATALOG/TOURS/PAGE")]
    public async Task Management_catalog_endpoint_rejects_anonymous_requests(string path)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var cacheControl = response.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.NoStore.ShouldBeTrue();
        response.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
        var expires = response.Headers.NonValidated.TryGetValues("Expires", out var values)
            ? values
            : response.Content.Headers.NonValidated["Expires"];
        expires.ShouldHaveSingleItem().ShouldBe("Thu, 01 Jan 1970 00:00:00 GMT");
    }

    [Fact]
    public async Task Management_catalog_endpoint_rejects_a_token_from_an_untrusted_issuer()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureClientWithUntrustedIssuer(client);

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/catalog/tours/page", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Management_catalog_endpoint_rejects_a_token_for_another_audience()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureClientWithWrongAudience(client);

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/catalog/tours/page", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Management_catalog_endpoint_rejects_an_authenticated_role_without_permissions()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Guest");

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/catalog/tours/page", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var cacheControl = response.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.NoStore.ShouldBeTrue();
        response.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
        var expires = response.Headers.NonValidated.TryGetValues("Expires", out var values)
            ? values
            : response.Content.Headers.NonValidated["Expires"];
        expires.ShouldHaveSingleItem().ShouldBe("Thu, 01 Jan 1970 00:00:00 GMT");
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Operator")]
    public async Task Management_catalog_read_endpoint_accepts_supported_roles(string role)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourId = Guid.CreateVersion7();
        var tourStore = new TestCatalogTourReadModelStore();
        await tourStore.UpsertDraft(new CatalogTourDraftReadModel(
            tourId, Guid.CreateVersion7(), "ROLE-TOUR", "Role Test Tour", "role-test-tour",
            false, 1, TimeProvider.System.GetUtcNow()), ct);
        await using var factory = CatalogApiTestHost.Create(tourStore, new TestPublicContentStore());
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);

        // Act
        using var response = await client.GetAsync(new Uri("/api/v1/catalog/tours/page", UriKind.Relative), ct);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tour = payload.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        tour.GetProperty("id").GetGuid().ShouldBe(tourId);
        tour.GetProperty("title").GetString().ShouldBe("Role Test Tour");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Guest", HttpStatusCode.Forbidden)]
    public async Task Management_media_preview_rejects_unauthorized_roles(string? role, HttpStatusCode expectedStatusCode)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/preview/640/jpg", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Operator")]
    public async Task Management_media_preview_accepts_catalog_read_roles(string role)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/preview/640/jpg", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/v1/public/catalog/tours/browse/page", HttpStatusCode.OK)]
    [InlineData("/api/v1/public/catalog/tours/missing", HttpStatusCode.NotFound)]
    [InlineData("/api/v1/public/catalog/content/missing", HttpStatusCode.NotFound)]
    [InlineData("/api/v1/public/catalog/media/1d02ec44-41b5-4d3a-878b-89f53261a803/640/jpg", HttpStatusCode.NotFound)]
    public async Task Public_catalog_endpoints_allow_anonymous_requests(string path, HttpStatusCode expectedStatusCode)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
    }

    [Theory]
    [InlineData("PUT", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/presentation")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/publish")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/unpublish")]
    [InlineData("PUT", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-review")]
    [InlineData("POST", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-draft")]
    [InlineData("PUT", "/api/v1/catalog/public-content/home.hero")]
    public async Task Management_catalog_mutation_endpoints_reject_anonymous_requests(string method, string path)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative))
        {
            Content = JsonContent.Create(new { })
        };

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("PUT", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/presentation")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/publish")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/unpublish")]
    [InlineData("PUT", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-review")]
    [InlineData("POST", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-draft")]
    [InlineData("PUT", "/api/v1/catalog/public-content/home.hero")]
    public async Task Management_catalog_mutation_endpoints_reject_an_authenticated_role_without_permissions(string method, string path)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Guest");
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative))
        {
            Content = JsonContent.Create(new { })
        };

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("Admin", "PUT", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/presentation", HttpStatusCode.BadRequest)]
    [InlineData("Admin", "POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/publish", HttpStatusCode.BadRequest)]
    [InlineData("Admin", "POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/unpublish", HttpStatusCode.BadRequest)]
    [InlineData("Admin", "PUT", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-review", HttpStatusCode.PreconditionRequired)]
    [InlineData("Admin", "POST", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-draft", HttpStatusCode.PreconditionRequired)]
    [InlineData("Operator", "PUT", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/presentation", HttpStatusCode.BadRequest)]
    [InlineData("Operator", "PUT", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-review", HttpStatusCode.PreconditionRequired)]
    [InlineData("Operator", "POST", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-draft", HttpStatusCode.PreconditionRequired)]
    [InlineData("Admin", "PUT", "/api/v1/catalog/public-content/home.hero", HttpStatusCode.BadRequest)]
    [InlineData("Operator", "PUT", "/api/v1/catalog/public-content/home.hero", HttpStatusCode.BadRequest)]
    public async Task Management_catalog_mutation_endpoints_accept_supported_roles(
        string role,
        string method,
        string path,
        HttpStatusCode expectedStatusCode)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative))
        {
            Content = JsonContent.Create(new { })
        };

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
    }

    [Theory]
    [InlineData("publish")]
    [InlineData("unpublish")]
    public async Task Catalog_publication_endpoints_reject_operator_role(string transition)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.PostAsJsonAsync(
            new Uri($"/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/{transition}", UriKind.Relative),
            new CatalogTourPublicationRequest { ExpectedVersion = 1 },
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Guest", HttpStatusCode.Forbidden)]
    public async Task Catalog_tour_image_upload_rejects_unauthorized_roles(string? role, HttpStatusCode expectedStatusCode)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]), "file", "tour.png");
        content.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        content.Add(new StringContent("Tour image"), "altText");

        // Act
        using var response = await client.PostAsync(
            new Uri("/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/images", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatusCode);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Operator")]
    public async Task Catalog_tour_image_upload_accepts_catalog_write_roles(string role)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous();
        using var client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]), "file", "tour.png");
        content.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        content.Add(new StringContent("Tour image"), "altText");

        // Act
        using var response = await client.PostAsync(
            new Uri("/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/images", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
