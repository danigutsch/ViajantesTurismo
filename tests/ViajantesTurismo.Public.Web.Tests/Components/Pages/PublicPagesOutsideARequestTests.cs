using Bunit;
using Microsoft.AspNetCore.Http;
using ViajantesTurismo.Public.Web.Tests.Components.Shared;
using GalleryAlbumPage = ViajantesTurismo.Public.Web.Components.Pages.GalleryAlbum;
using GalleryPage = ViajantesTurismo.Public.Web.Components.Pages.Gallery;
using HomePage = ViajantesTurismo.Public.Web.Components.Pages.Home;
using NotFoundPage = ViajantesTurismo.Public.Web.Components.Pages.NotFound;
using TourDetails = ViajantesTurismo.Public.Web.Components.Pages.Tours.Details;
using TourIndex = ViajantesTurismo.Public.Web.Components.Pages.Tours.Index;

namespace ViajantesTurismo.Public.Web.Tests.Components.Pages;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Component)]
public sealed class PublicPagesOutsideARequestTests : BunitContext
{
    private readonly FakePublicCatalogApiClient _catalog = new();

    public PublicPagesOutsideARequestTests() => PublicMediaComponentTestsHelpers.AddPageServices(Services, _catalog);

    [Theory]
    [InlineData("/en", "Loading tours...", "Browse all tours")]
    [InlineData("/pt", "Carregando viagens...", "Veja todas as viagens")]
    public async Task Home_shows_a_localized_loading_message_until_the_catalog_answers(string path, string loading, string browseAll)
    {
        // Arrange
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _catalog.ListAndContentResponseGate = answer.Task;
        _catalog.AddTour(PublicTourTestData.CreateDetails("coastal-ride", "Coastal Ride"));

        // Act
        var cut = Render<HomePage>(parameters => parameters.AddCascadingValue(PublicPageCulture.FromPath(new PathString(path))));
        var pending = cut.Find("p em").TextContent;
        answer.SetResult();
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Coastal Ride", StringComparison.Ordinal));

        // Assert
        pending.ShouldBe(loading);
        cut.Markup.ShouldContain(browseAll, StringComparison.Ordinal);
        cut.Markup.ShouldNotContain(loading, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_shows_the_fallback_when_the_catalog_fails_outside_a_request()
    {
        // Arrange
        _catalog.FailListRequests = true;

        // Act
        var cut = Render<HomePage>();

        // Assert
        cut.Markup.ShouldContain("Tours could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Fact]
    public void Tour_index_shows_the_fallback_when_the_catalog_fails_outside_a_request()
    {
        // Arrange
        _catalog.FailListRequests = true;

        // Act
        var cut = Render<TourIndex>();

        // Assert
        cut.Markup.ShouldContain("Tours could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Fact]
    public void Tour_details_show_the_fallback_when_the_catalog_fails_outside_a_request()
    {
        // Arrange
        _catalog.FailDetailsRequests = true;

        // Act
        var cut = Render<TourDetails>(parameters => parameters.Add(page => page.Slug, "coastal-ride"));

        // Assert
        cut.Find("h1").TextContent.ShouldBe("Tour unavailable");
        cut.Markup.ShouldContain("This tour could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Fact]
    public void Gallery_index_shows_the_fallback_when_the_catalog_fails_outside_a_request()
    {
        // Arrange
        _catalog.FailListRequests = true;

        // Act
        var cut = Render<GalleryPage>();

        // Assert
        cut.Markup.ShouldContain("The gallery could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Fact]
    public void Gallery_album_shows_the_fallback_when_the_catalog_fails_outside_a_request()
    {
        // Arrange
        _catalog.FailDetailsRequests = true;

        // Act
        var cut = Render<GalleryAlbumPage>(parameters => parameters.Add(page => page.AlbumSlug, "coastal-ride"));

        // Assert
        cut.Markup.ShouldContain("This album could not be loaded right now. Try again later.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/missing", "Page not found", "The page you requested could not be found.")]
    [InlineData("/pt/missing", "Página não encontrada", "A página solicitada não foi encontrada.")]
    public void Not_found_page_is_localized_outside_a_request(string path, string heading, string message)
    {
        // Arrange
        var culture = PublicPageCulture.FromPath(new PathString(path));

        // Act
        var cut = Render<NotFoundPage>(parameters => parameters.AddCascadingValue(culture));

        // Assert
        cut.Find("h1").TextContent.ShouldBe(heading);
        cut.Find("p").TextContent.ShouldBe(message);
    }
}
