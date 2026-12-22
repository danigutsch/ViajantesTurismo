using ViajantesTurismo.Public.Web.Tests.Branding;

namespace ViajantesTurismo.Public.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class TourPagesTests
{
    [Fact]
    public async Task Public_tour_index_returns_a_bounded_window_and_has_a_crawlable_localized_next_page()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        for (var number = 1; number <= 803; number++)
        {
            var slug = FormattableString.Invariant($"page-ride-{number:D3}");
            var title = FormattableString.Invariant($"Page Ride {number:D3}");
            catalogApi.AddTour(PublicTourTestData.CreateDetails(slug, title));
        }

        await using var site = PublicSite.Start(catalogApi, canonicalOrigin: "https://public.example.test");

        // Act
        using var first = await site.Get("/pt/group-bike-tours");
        using var next = await site.Get("/pt/group-bike-tours?page=2");

        // Assert
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        next.StatusCode.ShouldBe(HttpStatusCode.OK);
        var firstHeadings = first.Text.Split("<h2 class=\"site-card__title\">", StringSplitOptions.None).Length - 1;
        var nextHeadings = next.Text.Split("<h2 class=\"site-card__title\">", StringSplitOptions.None).Length - 1;
        firstHeadings.ShouldBe(12);
        nextHeadings.ShouldBe(12);
        first.Text.ShouldContain("Page Ride 012", StringComparison.Ordinal);
        first.Text.ShouldNotContain("Page Ride 013", StringComparison.Ordinal);
        first.Text.ShouldContain("href=\"/pt/group-bike-tours?page=2\"", StringComparison.Ordinal);
        next.Text.ShouldContain("Page Ride 013", StringComparison.Ordinal);
        next.Text.ShouldNotContain("Page Ride 012", StringComparison.Ordinal);
        next.Text.ShouldContain("rel=\"canonical\" href=\"https://public.example.test/pt/group-bike-tours?page=2\"", StringComparison.Ordinal);
        PrerenderedComponentState.ShouldKeepServerStateBelow(first.Text);
        PrerenderedComponentState.ShouldKeepServerStateBelow(next.Text);
    }

    [Fact]
    public async Task Public_tour_detail_displays_a_cover_and_one_window_of_a_large_photo_collection()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        var photos = Enumerable.Range(0, 803)
            .Select(index => PublicTourTestData.CreateImage(FormattableString.Invariant($"Road photo {index:D3}")) with
            {
                IsCover = index == 0,
                SortOrder = index
            })
            .ToArray();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("large-photo-tour", "Large photo tour") with
        {
            Images = photos
        });
        await using var site = PublicSite.Start(catalogApi, canonicalOrigin: "https://public.example.test");

        // Act
        using var response = await site.Get("/en/group-bike-tours/large-photo-tour");
        using var next = await site.Get("/en/group-bike-tours/large-photo-tour?page=2");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var photoElements = response.Text.Split("alt=\"Road photo ", StringSplitOptions.None).Length - 1;
        photoElements.ShouldBe(7);
        response.Text.ShouldContain("alt=\"Road photo 000\"", StringComparison.Ordinal);
        response.Text.ShouldContain("alt=\"Road photo 006\"", StringComparison.Ordinal);
        response.Text.ShouldNotContain("alt=\"Road photo 007\"", StringComparison.Ordinal);
        response.Text.ShouldContain("href=\"/en/group-bike-tours/large-photo-tour?page=2\"", StringComparison.Ordinal);
        next.StatusCode.ShouldBe(HttpStatusCode.OK);
        next.Text.ShouldContain("alt=\"Road photo 000\"", StringComparison.Ordinal);
        next.Text.ShouldContain("alt=\"Road photo 007\"", StringComparison.Ordinal);
        next.Text.ShouldNotContain("alt=\"Road photo 006\"", StringComparison.Ordinal);
        next.Text.ShouldContain("rel=\"canonical\" href=\"https://public.example.test/en/group-bike-tours/large-photo-tour?page=2\"", StringComparison.Ordinal);
        PrerenderedComponentState.ShouldKeepServerStateBelow(response.Text);
        PrerenderedComponentState.ShouldKeepServerStateBelow(next.Text);
    }

    [Theory]
    [InlineData("/en/group-bike-tours?page=0")]
    [InlineData("/pt/group-bike-tours?page=99")]
    [InlineData("/en/group-bike-tours/camino-norte?page=invalid")]
    public async Task Invalid_public_tour_pages_return_not_found_without_redirecting(string path)
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get(path);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task Public_tour_details_loads_one_photo_page_when_branding_finishes_after_render_starts()
    {
        // Arrange
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var detailsStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowBranding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var catalogApi = new FakePublicCatalogApiClient { DetailsPageStarted = detailsStarted };
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        var brandingApi = new FakeBrandingApiClient { ResponseGate = allowBranding.Task };
        brandingApi.SetBranding(PublicWebThemeTestsHelpers.CreateBranding());
        await using var site = PublicSite.Start(catalogApi, brandingApi);

        // Act
        var request = site.Get("/pt/group-bike-tours/camino-norte", deadline.Token);
        await FakePublicCatalogApiClient.ReleaseResponsesAfter(detailsStarted.Task, allowBranding, deadline.Token);
        using var response = await request;

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeStored();
        response.Text.ShouldContain("Camino Norte", StringComparison.Ordinal);
        response.Text.ShouldContain("Camino Riders", StringComparison.Ordinal);
        catalogApi.DetailsPageRequestCount.ShouldBe(1);
    }


    [Fact]
    public async Task Public_tour_list_returns_published_tours_when_catalog_loads()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));

        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("<h2 class=\"site-card__title\"><a href=\"/en/group-bike-tours/camino-norte\">Camino Norte</a></h2>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_tour_list_returns_unavailable_message_when_catalog_fails()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient { FailListRequests = true };

        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Text.ShouldContain("Tours could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_tour_details_returns_tour_content_when_catalog_loads()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));

        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours/camino-norte");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("<h1 class=\"site-hero__title\">Camino Norte</h1>", StringComparison.Ordinal);
        response.Text.ShouldContain("Discover Camino Norte by bicycle.", StringComparison.Ordinal);
        response.Text.ShouldContain("A detailed description of Camino Norte.", StringComparison.Ordinal);
        response.Text.ShouldContain("Day one: explore Camino Norte.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_tour_details_show_each_paragraph_and_line_of_the_description_and_itinerary()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte") with
        {
            Description = "Ride the coast.\n\nSleep in <villages>.",
            Itinerary = "Day 1: arrive\nDay 2: ride\n\nDay 3: leave"
        });
        await using var site = PublicSite.Start(catalogApi);

        // Act
        var content = await site.Read("/en/group-bike-tours/camino-norte");

        // Assert
        content.ShouldContain("<p>Ride the coast.</p><p>Sleep in &lt;villages&gt;.</p>", StringComparison.Ordinal);
        content.ShouldContain("<p>Day 1: arrive<br />Day 2: ride</p><p>Day 3: leave</p>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_tour_details_use_configured_canonical_origin_for_social_metadata()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        var image = PublicTourTestData.CreateImage("Cyclists on the Camino");
        var tour = PublicTourTestData.CreateDetails("camino-norte", "Camino Norte") with
        {
            SeoTitle = "Camino Norte cycling tour",
            SeoDescription = "Cycle the Camino Norte with Viajantes Turismo.",
            Images = [image]
        };
        catalogApi.AddTour(tour);

        await using var site = PublicSite.Start(
            catalogApi,
            canonicalOrigin: "https://public.example.test");

        // Act
        using var response = await site.GetAsHost("/en/group-bike-tours/camino-norte", "attacker.example.test");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("<title>Camino Norte cycling tour</title>", StringComparison.Ordinal);
        response.Text.ShouldContain("name=\"description\" content=\"Cycle the Camino Norte with Viajantes Turismo.\"", StringComparison.Ordinal);
        response.Text.ShouldContain("rel=\"canonical\" href=\"https://public.example.test/en/group-bike-tours/camino-norte\"", StringComparison.Ordinal);
        response.Text.ShouldContain("property=\"og:title\" content=\"Camino Norte cycling tour\"", StringComparison.Ordinal);
        response.Text.ShouldContain("property=\"og:url\" content=\"https://public.example.test/en/group-bike-tours/camino-norte\"", StringComparison.Ordinal);
        response.Text.ShouldContain($"property=\"og:image\" content=\"https://public.example.test/catalog/media/{image.Id}/640/jpg\"", StringComparison.Ordinal);
        response.Text.ShouldNotContain("attacker.example.test", StringComparison.Ordinal);
        var coverAltOccurrences = response.Text.Split("alt=\"Cyclists on the Camino\"", StringSplitOptions.None).Length - 1;
        coverAltOccurrences.ShouldBe(1);
    }

    [Fact]
    public async Task Public_tour_details_encode_presentation_and_metadata_as_plain_text()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("safe-tour", "Safe Tour") with
        {
            Summary = "<script>alert('summary')</script>",
            Description = "<img src=x onerror=alert('description')>",
            SeoTitle = "Tour title\"><script>alert('title')</script>",
            SeoDescription = "Description\"><script>alert('metadata')</script>"
        });
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours/safe-tour");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("&lt;script&gt;", StringComparison.Ordinal);
        response.Text.ShouldContain("&lt;img src=x", StringComparison.Ordinal);
        response.Text.ShouldNotContain("<script>alert", StringComparison.OrdinalIgnoreCase);
        response.Text.ShouldNotContain("<img src=x", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Public_tour_details_returns_unavailable_when_catalog_fails()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient { FailDetailsRequests = true };

        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours/camino-norte");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Text.ShouldContain("<h1 class=\"site-section__title\">Tour unavailable</h1>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_tour_details_returns_service_unavailable_without_caching_when_upstream_is_cancelled()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient { ThrowOperationCanceledExceptionOnDetailsRequests = true };
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours/camino-norte");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.ShouldNotBeStored();
        response.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
    }

    [Fact]
    public async Task Public_tour_details_returns_not_found_when_tour_is_not_published()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var response = await site.Get("/en/group-bike-tours/missing-tour");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.ShouldNotBeStored();
        response.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
        response.Text.ShouldContain("<h1 class=\"site-section__title\">Page not found</h1>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Portuguese_tour_details_label_the_sections_and_the_photo_pager_in_the_page_language()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        var photos = Enumerable.Range(0, 9)
            .Select(index => PublicTourTestData.CreateImage(FormattableString.Invariant($"Foto da estrada {index}")) with
            {
                IsCover = index == 0,
                SortOrder = index
            })
            .ToArray();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("caminho-norte", "Caminho Norte") with
        {
            Images = photos
        });
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/pt/group-bike-tours/caminho-norte");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.DecodedText.ShouldContain("Sobre esta viagem", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("Roteiro", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("Galeria", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("Todas as viagens", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("aria-label=\"Páginas de fotos\"", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("Próxima", StringComparison.Ordinal);
        response.DecodedText.ShouldContain("href=\"/pt/group-bike-tours/caminho-norte?page=2\"", StringComparison.Ordinal);
    }
}
