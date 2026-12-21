using ViajantesTurismo.Catalog.Application.Tests.Scenarios;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.StepDefinitions;

[Binding]
public sealed class PublicContentWorkflowSteps(CatalogApiScenario scenario)
{
    private string contentKey = string.Empty;
    private UpsertPublicContentRequest? request;
    private HttpResponseMessage? response;
    private PublicContentDto? savedContent;

    [Given("localized public content for key {string} includes English and Portuguese variants")]
    public void GivenLocalizedPublicContentForKeyIncludesEnglishAndPortugueseVariants(string key)
    {
        contentKey = key;
        request = EnglishContent();
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco", RequiresHumanReview = true });
    }

    [Given("localized public content for key {string} includes only English")]
    public void GivenLocalizedPublicContentForKeyIncludesOnlyEnglish(string key)
    {
        contentKey = key;
        request = EnglishContent();
    }

    [When("I save the public content")]
    public async Task WhenISaveThePublicContent() =>
        response = await scenario.SavePublicContent(contentKey, request.ShouldNotBeNull());

    [Then("the public content should be stored for key {string}")]
    public async Task ThenThePublicContentShouldBeStoredForKey(string expectedKey)
    {
        var content = await response.ShouldHaveStatus(HttpStatusCode.OK).Content.ReadFromJsonAsync<PublicContentDto>(TestContext.Current.CancellationToken);
        content.ShouldNotBeNull().Key.ShouldBe(expectedKey);
        savedContent = content;
    }

    [Then("the public content should require review before publication")]
    public void ThenThePublicContentShouldRequireReviewBeforePublication()
    {
        savedContent.ShouldNotBeNull().PublicationState.ShouldBe("ReviewRequired");
    }

    [Then("the public content workflow should report a localization validation problem")]
    public async Task ThenThePublicContentWorkflowShouldReportALocalizationValidationProblem() =>
        await response.ShouldReportInvalidField("Variants");

    [AfterScenario]
    public void DisposeResponse() => response?.Dispose();

    private static UpsertPublicContentRequest EnglishContent()
    {
        var content = new UpsertPublicContentRequest
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        content.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" });
        return content;
    }
}
