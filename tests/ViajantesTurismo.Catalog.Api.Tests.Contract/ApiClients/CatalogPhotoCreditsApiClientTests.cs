using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies the Catalog photo credit HTTP contract.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogPhotoCreditsApiClientTests
{
    private const string Image = "33333333-3333-3333-3333-333333333333";
    private const string CreditRoute = $"/api/v1/catalog/media/images/{Image}/credit";

    [Fact]
    public async Task GetCredit_reads_the_credit_review_for_the_image()
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        const string body = $$"""
            {"imageId":"{{Image}}","status":"Recorded",
             "credit":{"creatorName":"Ana Souza","creatorKind":"Person","license":"CcBy"},"audit":[]}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse(body);
        });
        var sut = new CatalogPhotoCreditsApiClient(client);

        // Act
        var outcome = await sut.GetCredit(Guid.Parse(Image), TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Get);
        path.ShouldBe(CreditRoute);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var review = outcome.Value.ShouldNotBeNull();
        review.ImageId.ShouldBe(Guid.Parse(Image));
        review.Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
        review.Credit.CreatorName.ShouldBe("Ana Souza");
        review.Credit.CreatorKind.ShouldBe(CatalogPhotoCreditCreatorKind.Person);
        review.Credit.License.ShouldBe(CatalogPhotoCreditLicense.CcBy);
        review.Audit.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetCredit_returns_not_found_when_the_image_has_no_credit()
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogPhotoCreditsApiClient(client);

        // Act
        var outcome = await sut.GetCredit(Guid.Parse(Image), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task RecordCredit_puts_the_credit_on_the_image_credit_route()
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        var requestBody = string.Empty;
        const string body = $$"""
            {"imageId":"{{Image}}","status":"Recorded",
             "credit":{"creatorName":"Ana Souza","creatorKind":"Person","license":"CcBy"},"audit":[]}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            requestBody = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            return ContractHttpClientTestHelper.JsonResponse(body);
        });
        var sut = new CatalogPhotoCreditsApiClient(client);
        var credit = new CatalogPhotoCreditDto
        {
            CreatorName = "Ana Souza",
            CreatorKind = CatalogPhotoCreditCreatorKind.Person,
            License = CatalogPhotoCreditLicense.CcBy
        };

        // Act
        var outcome = await sut.RecordCredit(Guid.Parse(Image), credit, entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Put);
        path.ShouldBe(CreditRoute);
        requestBody.ShouldContain("\"creatorName\":\"Ana Souza\"", StringComparison.Ordinal);
        requestBody.ShouldContain("\"creatorKind\":\"Person\"", StringComparison.Ordinal);
        requestBody.ShouldContain("\"license\":\"CcBy\"", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
    }

    [Fact]
    public async Task RecordCredit_rejects_a_missing_credit_before_sending()
    {
        // Arrange
        var requestCount = 0;
        using var client = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            requestCount++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = new CatalogPhotoCreditsApiClient(client);

        // Act
        Func<Task> action = async () => await sut.RecordCredit(Guid.Parse(Image), null!, entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        requestCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("approve", CatalogPhotoCreditStatus.Approved)]
    [InlineData("publish", CatalogPhotoCreditStatus.Published)]
    [InlineData("withdraw", CatalogPhotoCreditStatus.Withdrawn)]
    public async Task Credit_transitions_post_to_their_own_route_and_read_the_new_status(string operation, CatalogPhotoCreditStatus status)
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        var hasContent = true;
        string? ifMatch = null;
        var body = $$"""
            {"imageId":"{{Image}}","status":"{{status}}",
             "credit":{"creatorName":"Ana Souza","creatorKind":"Person","license":"CcBy"},"audit":[]}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            hasContent = request.Content is not null;
            ifMatch = request.Headers.IfMatch.ToString();
            return ContractHttpClientTestHelper.JsonResponse(body);
        });
        var sut = new CatalogPhotoCreditsApiClient(client);
        var imageId = Guid.Parse(Image);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = operation switch
        {
            "approve" => await sut.ApproveCredit(imageId, "\"7\"", ct),
            "publish" => await sut.PublishCredit(imageId, "\"7\"", ct),
            _ => await sut.WithdrawCredit(imageId, "\"7\"", ct)
        };

        // Assert
        method.ShouldBe(HttpMethod.Post);
        path.ShouldBe($"{CreditRoute}/{operation}");
        hasContent.ShouldBeFalse();
        ifMatch.ShouldBe("\"7\"");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().Status.ShouldBe(status);
    }

    [Fact]
    public async Task Credit_transitions_preserve_a_conflict_without_a_review()
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Conflict));
        var sut = new CatalogPhotoCreditsApiClient(client);

        // Act
        var outcome = await sut.PublishCredit(Guid.Parse(Image), "\"2\"", TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired, ApiProblemCodes.PreconditionRequired, HttpOutcomeKind.Conflict, CreditRoute)]
    [InlineData(null, HttpStatusCode.Conflict, ApiProblemCodes.ConcurrencyConflict, HttpOutcomeKind.Conflict, CreditRoute)]
    [InlineData("\"3\"", HttpStatusCode.PreconditionFailed, ApiProblemCodes.PreconditionFailed, HttpOutcomeKind.UnexpectedStatus, null)]
    public async Task RecordCredit_tells_a_recorded_credit_from_a_changed_one(
        string? entityTag, HttpStatusCode answer, string code, HttpOutcomeKind expectedKind, string? expectedLocation)
    {
        // Arrange
        string? ifMatch = null;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            ifMatch = request.Headers.IfMatch.Count == 0 ? null : request.Headers.IfMatch.ToString();
            return ContractHttpClientTestHelper.JsonResponse($$"""{"{{ApiProblemCodes.ExtensionName}}":"{{code}}"}""", answer);
        });
        var sut = new CatalogPhotoCreditsApiClient(client);

        // Act
        var outcome = await sut.RecordCredit(
            Guid.Parse(Image), new CatalogPhotoCreditDto { CreatorName = "Ana Souza" }, entityTag, TestContext.Current.CancellationToken);
        var location = outcome.Location?.OriginalString;

        // Assert
        ifMatch.ShouldBe(entityTag);
        outcome.Kind.ShouldBe(expectedKind);
        outcome.StatusCode.ShouldBe(answer);
        location.ShouldBe(expectedLocation);
    }
}
