using System.Net;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.HttpClients;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class PublicContentApiClientTests
{
    [Fact]
    public async Task GetContent_requests_management_public_content_endpoint_and_skips_null_items()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                [
                  {
                    "key":"home.hero",
                    "sourceLanguage":"en-US",
                    "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false},{"language":"pt-BR","title":"Bem-vindo","body":"Pedale conosco","requiresHumanReview":true}],
                    "publicationState":"ReviewRequired"
                  },
                  null
                ]
                """);
        });
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContent(TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/catalog/public-content");
        var content = outcome.Value.ShouldNotBeNull();
        var entry = content.ShouldHaveSingleItem();
        entry.Key.ShouldBe("home.hero");
    }

    [Theory]
    [InlineData(null, "/api/v1/catalog/public-content-overview")]
    [InlineData("2", "/api/v1/catalog/public-content-overview?page=2")]
    [InlineData("2&sort=state", "/api/v1/catalog/public-content-overview?page=2%26sort%3Dstate")]
    public async Task GetContentPage_requests_the_typed_overview_with_a_single_page_parameter(string? page, string expectedPath)
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "items": [{ "key": "PAGE", "publicationState": "Published" }], "total": 25 }
                """);
        });
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContentPage(page, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe(expectedPath);
        var overview = outcome.Value.ShouldNotBeNull();
        overview.Total.ShouldBe(25);
        overview.Items.ShouldHaveSingleItem().ShouldBe(new PublicContentOverviewItemDto("PAGE", "Published"));
    }

    [Fact]
    public async Task GetContent_by_key_returns_null_when_endpoint_returns_not_found()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContent("home.hero", TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("home/hero", "/api/v1/catalog/public-content/home/hero")]
    [InlineData("/home//hero/", "/api/v1/catalog/public-content/home/hero")]
    [InlineData("home / hero", "/api/v1/catalog/public-content/home/hero")]
    public async Task GetContent_by_key_normalizes_and_escapes_key_segments(string key, string expectedPath)
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                {
                  "key":"home.hero",
                  "sourceLanguage":"en-US",
                  "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false}],
                  "publicationState":"Published"
                }
                """);
        });
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContent(key, TestContext.Current.CancellationToken);

        // Assert
        outcome.Value.ShouldNotBeNull();
        requestPath.ShouldBe(expectedPath);
    }

    [Fact]
    public async Task SaveContent_sends_upsert_request_to_keyed_endpoint()
    {
        // Arrange
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                {
                  "key":"home.hero",
                  "sourceLanguage":"en-US",
                  "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false},{"language":"pt-BR","title":"Bem-vindo","body":"Pedale conosco","requiresHumanReview":true}],
                  "publicationState":"ReviewRequired"
                }
                """);
        });
        var sut = new PublicContentApiClient(httpClient);
        var request = new UpsertPublicContentRequest
        {
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = "Welcome", Body = "Ride with us" });
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco", RequiresHumanReview = true });

        // Act
        var outcome = await sut.SaveContent("/home//hero/", request, TestContext.Current.CancellationToken);

        // Assert
        requestMethod.ShouldBe("PUT");
        requestPath.ShouldBe("/api/v1/catalog/public-content/home/hero");
        var saved = outcome.Value.ShouldNotBeNull();
        saved.PublicationState.ShouldBe("ReviewRequired");
    }

    [Fact]
    public async Task SaveContent_returns_validation_problem_outcome_when_server_returns_validation_problem()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
        {
            var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(PublicContentVariantDto.Title)] = ["Title is required."]
            });

            return new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = JsonContent.Create(problem)
            };
        });
        var sut = new PublicContentApiClient(httpClient);
        var request = new UpsertPublicContentRequest
        {
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.EnglishUnitedStates, Title = string.Empty, Body = "Ride with us" });
        request.Variants.Add(new PublicContentVariantDto { Language = PublicContentLanguageTags.PortugueseBrazil, Title = "Bem-vindo", Body = "Pedale conosco" });

        // Act
        var outcome = await sut.SaveContent("home.hero", request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        var errors = outcome.ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldContain(nameof(PublicContentVariantDto.Title));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task GetContent_preserves_a_failed_outcome_without_an_empty_content_list(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new PublicContentApiClient(httpClient);

        // Act
        var outcome = await sut.GetContent(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }
}
