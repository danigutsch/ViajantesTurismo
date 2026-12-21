using System.Net;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class PublicContentApiClientTests
{
    [Theory]
    [InlineData(null, "/api/v1/catalog/public-content-overview")]
    [InlineData("2", "/api/v1/catalog/public-content-overview?page=2")]
    [InlineData("2&sort=state", "/api/v1/catalog/public-content-overview?page=2%26sort%3Dstate")]
    public async Task GetContentPage_requests_the_typed_overview_with_a_single_page_parameter(string? page, string expectedPath)
    {
        // Arrange
        using var api = RecordedApi.Replying("""
                { "items": [{ "key": "PAGE", "publicationState": "Published" }], "total": 25 }
                """);
        var sut = new PublicContentApiClient(api.Client);

        // Act
        var outcome = await sut.GetContentPage(page, TestContext.Current.CancellationToken);

        // Assert
        api.Path.ShouldBe(expectedPath);
        var overview = outcome.Value.ShouldNotBeNull();
        overview.Total.ShouldBe(25);
        overview.Items.ShouldHaveSingleItem().ShouldBe(new PublicContentOverviewItemDto("PAGE", "Published"));
    }

    [Fact]
    public async Task GetContent_by_key_returns_null_when_endpoint_returns_not_found()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new PublicContentApiClient(api.Client);

        // Act
        var outcome = await sut.GetContent("home.hero", TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Theory]
    [InlineData("home/hero", "/api/v1/catalog/public-content/home/hero")]
    [InlineData("/home//hero/", "/api/v1/catalog/public-content/home/hero")]
    [InlineData("home / hero", "/api/v1/catalog/public-content/home/hero")]
    public async Task GetContent_by_key_normalizes_and_escapes_key_segments(string key, string expectedPath)
    {
        // Arrange
        using var api = RecordedApi.Replying("""
                {
                  "id":"01980000-0000-7000-8000-000000000001",
                  "key":"home.hero",
                  "sourceLanguage":"en-US",
                  "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false}],
                  "publicationState":"Published"
                }
                """);
        var sut = new PublicContentApiClient(api.Client);

        // Act
        var outcome = await sut.GetContent(key, TestContext.Current.CancellationToken);

        // Assert
        outcome.Value.ShouldNotBeNull();
        api.Path.ShouldBe(expectedPath);
    }

    [Fact]
    public async Task SaveContent_sends_upsert_request_to_keyed_endpoint()
    {
        // Arrange
        using var api = RecordedApi.Replying("""
                {
                  "id":"01980000-0000-7000-8000-000000000001",
                  "key":"home.hero",
                  "sourceLanguage":"en-US",
                  "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false},{"language":"pt-BR","title":"Bem-vindo","body":"Pedale conosco","requiresHumanReview":true}],
                  "publicationState":"ReviewRequired"
                }
                """);
        var sut = new PublicContentApiClient(api.Client);
        var request = PublicContentRequests.WelcomeInEnglishAndPortuguese();

        // Act
        var outcome = await sut.SaveContent("/home//hero/", request, "\"3\"", TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("PUT /api/v1/catalog/public-content/home/hero");
        api.Body.ShouldContain($"\"id\":\"{request.Id}\"", StringComparison.Ordinal);
        api.IfMatch.ShouldBe("\"3\"");
        var saved = outcome.Value.ShouldNotBeNull();
        saved.PublicationState.ShouldBe("ReviewRequired");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired, "precondition_required", HttpOutcomeKind.Conflict, "/api/v1/catalog/public-content/home.hero")]
    [InlineData("\"3\"", HttpStatusCode.PreconditionFailed, "precondition_failed", HttpOutcomeKind.PreconditionFailed, null)]
    public async Task SaveContent_tells_a_stored_entry_from_a_changed_one(
        string? entityTag, HttpStatusCode answer, string code, HttpOutcomeKind expectedKind, string? expectedLocation)
    {
        // Arrange
        using var api = RecordedApi.Replying($$"""{"{{ApiProblemCodes.ExtensionName}}":"{{code}}"}""", answer);
        var sut = new PublicContentApiClient(api.Client);

        // Act
        var outcome = await sut.SaveContent("home.hero", CatalogConflictResponses.CreateContent(), entityTag, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expectedKind);
        outcome.StatusCode.ShouldBe(answer);
        outcome.Location.ShouldBe(expectedLocation is null ? null : new Uri(expectedLocation, UriKind.Relative));
    }

    [Fact]
    public async Task SaveContent_returns_validation_problem_outcome_when_server_returns_validation_problem()
    {
        // Arrange
        var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            [nameof(PublicContentVariantDto.Title)] = ["Title is required."]
        });
        using var api = RecordedApi.Replying(() => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = JsonContent.Create(problem)
        });
        var sut = new PublicContentApiClient(api.Client);
        var request = PublicContentRequests.WithAnUntitledEnglishVariant();

        // Act
        var outcome = await sut.SaveContent("home.hero", request, entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        var errors = outcome.ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldContain(nameof(PublicContentVariantDto.Title));
    }
}
