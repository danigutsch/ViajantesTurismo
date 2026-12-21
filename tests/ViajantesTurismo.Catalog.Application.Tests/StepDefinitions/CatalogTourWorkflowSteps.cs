using ViajantesTurismo.Catalog.Application.Tests.Scenarios;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.StepDefinitions;

[Binding]
public sealed class CatalogTourWorkflowSteps(CatalogApiScenario scenario)
{
    private HttpResponseMessage? response;

    [Given("a catalog tour draft exists for identifier {string}")]
    public async Task GivenACatalogTourDraftExistsForIdentifier(string identifier) => await scenario.HaveDraft(identifier);

    [Given("no catalog tour draft exists")]
    public void GivenNoCatalogTourDraftExists() => scenario.HaveNoDraft();

    [When("I publish the catalog tour with title {string} and slug {string}")]
    public async Task WhenIPublishTheCatalogTourWithTitleAndSlug(string title, string slug)
    {
        using var saved = await scenario.SavePresentation(title, slug);
        var presentation = await saved.Content.ReadFromJsonAsync<CatalogTourDto>(TestContext.Current.CancellationToken);
        response = await scenario.Publish(presentation.ShouldNotBeNull().Version);
    }

    [When("I save the catalog tour presentation with title {string} and slug {string}")]
    public async Task WhenISaveTheCatalogTourPresentationWithTitleAndSlug(string title, string slug) =>
        response = await scenario.SavePresentation(title, slug);

    [When("I try to publish a missing catalog tour")]
    public async Task WhenITryToPublishAMissingCatalogTour() => response = await scenario.Publish(1);

    [When("I try to publish the catalog tour without a title")]
    public async Task WhenITryToPublishTheCatalogTourWithoutATitle() =>
        response = await scenario.SavePresentation(string.Empty, "patagonia-2025");

    [Then("the catalog tour should be available to catalog editors")]
    public async Task ThenTheCatalogTourShouldBeAvailableToCatalogEditors()
    {
        response.ShouldNotBeNull();
        response.IsSuccessStatusCode.ShouldBeTrue();

        using var managementResponse = await scenario.Get($"/api/v1/catalog/tours/{scenario.CatalogTourId}");
        var tour = await managementResponse.ShouldHaveStatus(HttpStatusCode.OK).Content.ReadFromJsonAsync<CatalogTourDto>(TestContext.Current.CancellationToken);
        tour.ShouldNotBeNull().Id.ShouldBe(scenario.CatalogTourId);
    }

    [Then("the catalog tour should be visible publicly by slug {string}")]
    public async Task ThenTheCatalogTourShouldBeVisiblePubliclyBySlug(string slug)
    {
        using var publicResponse = await scenario.Get($"/api/v1/public/catalog/tours/{slug}");
        var page = await publicResponse.ShouldHaveStatus(HttpStatusCode.OK).Content.ReadFromJsonAsync<PublishedTourDetailsPageDto>(TestContext.Current.CancellationToken);
        page.ShouldNotBeNull();
        page.Tour.Slug.ShouldBe(slug);
        page.Page.ShouldBe(1);
    }

    [Then("the catalog tour should not be visible publicly by slug {string}")]
    public async Task ThenTheCatalogTourShouldNotBeVisiblePubliclyBySlug(string slug)
    {
        using var publicResponse = await scenario.Get($"/api/v1/public/catalog/tours/{slug}");
        publicResponse.ShouldHaveStatus(HttpStatusCode.NotFound);
    }

    [Then("the catalog tour workflow should report that the tour is unavailable")]
    public void ThenTheCatalogTourWorkflowShouldReportThatTheTourIsUnavailable() => response.ShouldHaveStatus(HttpStatusCode.NotFound);

    [Then("the catalog tour workflow should report a presentation validation problem")]
    public async Task ThenTheCatalogTourWorkflowShouldReportAPresentationValidationProblem() =>
        await response.ShouldReportInvalidField(nameof(UpsertCatalogTourPresentationRequest.Title));

    [AfterScenario]
    public void DisposeResponse() => response?.Dispose();
}
