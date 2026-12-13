using ViajantesTurismo.Public.Web.Tests.Components.Shared;

namespace ViajantesTurismo.Public.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicPageTransportExceptionTests
{
    [Theory]
    [InlineData("/pt", "Não foi possível carregar as viagens. Tente novamente mais tarde.")]
    [InlineData("/en", "Tours could not be loaded right now. Try again later.")]
    [InlineData("/pt/group-bike-tours", "Não foi possível carregar as viagens. Tente novamente mais tarde.")]
    [InlineData("/en/group-bike-tours", "Tours could not be loaded right now. Try again later.")]
    [InlineData("/pt/group-bike-tours/coastal-ride", "Não foi possível carregar esta viagem. Tente novamente mais tarde.")]
    [InlineData("/en/group-bike-tours/coastal-ride", "This tour could not be loaded right now. Try again later.")]
    [InlineData("/pt/gallery", "Não foi possível carregar a galeria. Tente novamente mais tarde.")]
    [InlineData("/en/gallery", "The gallery could not be loaded right now. Try again later.")]
    [InlineData("/pt/gallery/coastal-ride", "Não foi possível carregar este álbum. Tente novamente mais tarde.")]
    [InlineData("/en/gallery/coastal-ride", "This album could not be loaded right now. Try again later.")]
    public async Task A_page_shows_its_localized_fallback_without_caching_when_the_catalog_transport_throws(string path, string message)
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient
        {
            ThrowHttpRequestExceptionOnListRequests = true,
            ThrowHttpRequestExceptionOnDetailsRequests = true
        };
        const string tourTitle = "Coastal Ride";
        catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", tourTitle));
        await using var factory = PublicWebTestHost.CreateFactory(catalog);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(ct));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        html.ShouldContain(message, StringComparison.Ordinal);
        html.ShouldNotContain(tourTitle, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Home_keeps_the_default_hero_and_the_tours_when_the_content_transport_throws()
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient { ThrowHttpRequestExceptionOnContentRequests = true };
        catalog.AddContent("en-US", new PublicContentVariantDto { Title = "Published hero", Body = "Published body" });
        catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", "Coastal Ride"));
        await using var factory = PublicWebTestHost.CreateFactory(catalog);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri("/en", UriKind.Relative), ct);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(ct));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Cycle tourism around the world!", StringComparison.Ordinal);
        html.ShouldContain("Coastal Ride", StringComparison.Ordinal);
        html.ShouldNotContain("Published hero", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/pt/group-bike-tours/coastal-ride", "Viagem indisponível")]
    [InlineData("/en/group-bike-tours/coastal-ride", "Tour unavailable")]
    public async Task An_unavailable_tour_has_a_localized_heading(string path, string heading)
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient { FailDetailsRequests = true };
        await using var factory = PublicWebTestHost.CreateFactory(catalog);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(ct));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        html.ShouldContain($"<h1 class=\"site-section__title\">{heading}</h1>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tour_without_a_description_an_itinerary_or_extra_photos_omits_those_sections()
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient();
        catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", "Coastal Ride") with
        {
            Description = " ",
            Itinerary = string.Empty,
            Images = [PublicTourTestData.CreateImage("The cover")]
        });
        await using var factory = PublicWebTestHost.CreateFactory(catalog);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var response = await client.GetAsync(new Uri("/en/group-bike-tours/coastal-ride", UriKind.Relative), ct);
        var html = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<title>Coastal Ride - Viajantes Turismo</title>", StringComparison.Ordinal);
        html.ShouldContain("alt=\"The cover\"", StringComparison.Ordinal);
        html.ShouldNotContain("id=\"tour-description\"", StringComparison.Ordinal);
        html.ShouldNotContain("id=\"tour-itinerary\"", StringComparison.Ordinal);
        html.ShouldNotContain("id=\"tour-gallery\"", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/pt/gallery", "aria-label=\"Páginas da galeria\"", "Próxima", "href=\"/pt/gallery?page=2\"")]
    [InlineData("/en/gallery", "aria-label=\"Gallery pages\"", "Next", "href=\"/en/gallery?page=2\"")]
    public async Task A_gallery_index_with_more_albums_than_one_page_links_to_the_next_localized_page(
        string path, string pagerLabel, string nextText, string nextLink)
    {
        // Arrange
        var catalog = new FakePublicCatalogApiClient();
        for (var number = 1; number <= 25; number++)
        {
            catalog.AddTour(PublicTourTestData.CreateSummary(
                FormattableString.Invariant($"album-{number:D2}"),
                FormattableString.Invariant($"Album {number:D2}"),
                includeImage: true));
        }

        await using var factory = PublicWebTestHost.CreateFactory(catalog);
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetStringAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = WebUtility.HtmlDecode(response);

        // Assert
        html.ShouldContain(pagerLabel, StringComparison.Ordinal);
        html.ShouldContain(nextText, StringComparison.Ordinal);
        html.ShouldContain(nextLink, StringComparison.Ordinal);
        html.ShouldContain("Album 24", StringComparison.Ordinal);
        html.ShouldNotContain("Album 25", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_album_page_describes_only_its_credited_photos_as_structured_image_metadata()
    {
        // Arrange
        var credited = GalleryPhotoCreditsTestData.Photo(GalleryPhotoCreditsTestData.Credit(CatalogPhotoCreditLicense.CcBy) with
        {
            LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/")
        });
        var uncredited = GalleryPhotoCreditsTestData.Photo(null) with
        {
            SortOrder = 1
        };
        var catalog = new FakePublicCatalogApiClient();
        catalog.AddTour(PublicTourTestData.CreateSummary("coastal-ride", "Coastal Ride", includeImage: false) with
        {
            Images = [credited, uncredited]
        });
        await using var factory = PublicWebTestHost.CreateFactory(catalog, canonicalOrigin: "https://public.example.test");
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var html = await client.GetStringAsync(new Uri("/en/gallery/coastal-ride", UriKind.Relative), ct);
        using var document = await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(html, ct);

        // Assert
        var metadata = document.QuerySelectorAll("script[type='application/ld+json']").ShouldHaveSingleItem().TextContent;
        metadata.ShouldContain($"https://public.example.test/catalog/media/{credited.Id}/640/jpg", StringComparison.Ordinal);
        metadata.ShouldContain("Ana Silva", StringComparison.Ordinal);
        metadata.ShouldContain("https://creativecommons.org/licenses/by/4.0/", StringComparison.Ordinal);
        metadata.ShouldNotContain(uncredited.Id.ToString(), StringComparison.Ordinal);
    }
}
