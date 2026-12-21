using System.Net;
using System.Text.Json;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies the paging and limit rejections of the anonymous tour routes.</summary>
public sealed class PublicTourEndpointTests
{
    [Theory]
    [InlineData("/api/v1/public/catalog/tours/browse/sitemap?limit=0", "limit")]
    [InlineData("/api/v1/public/catalog/tours/browse/page?pageSize=0", "pageSize")]
    public async Task Public_tour_lists_reject_a_size_below_one(string path, string field)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Published(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        var problem = await CatalogProblem.Read(response, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.ShouldHaveFieldErrorContaining(field, "between 1 and");
        response.ShouldNotBeCached();
    }

    [Theory]
    [InlineData("/api/v1/public/catalog/tours/browse/page?page=99")]
    [InlineData("/api/v1/public/catalog/tours/andes?page=99")]
    public async Task Public_tour_pages_beyond_the_last_page_are_not_found(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Published(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Public_tour_sitemap_lists_published_tours_within_the_limit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Published(ct);
        using var client = scenario.CreateClient();

        // Act
        var entries = await client.GetFromJsonAsync<JsonElement>(
            new Uri("/api/v1/public/catalog/tours/browse/sitemap?limit=1", UriKind.Relative), ct);

        // Assert
        entries.GetArrayLength().ShouldBe(1);
        entries[0].GetProperty("slug").GetString().ShouldBe(scenario.Slug);
    }
}
