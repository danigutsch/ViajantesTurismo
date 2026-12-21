using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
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
        using var api = RecordedApi.Replying(CatalogPhotoCreditJson.Review(Image, "Recorded"));
        var sut = new CatalogPhotoCreditsApiClient(api.Client);

        // Act
        var outcome = await sut.GetCredit(Guid.Parse(Image), TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"GET {CreditRoute}");
        var review = outcome.ShouldSucceed();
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
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new CatalogPhotoCreditsApiClient(api.Client);

        // Act
        var outcome = await sut.GetCredit(Guid.Parse(Image), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task RecordCredit_puts_the_credit_on_the_image_credit_route()
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogPhotoCreditJson.Review(Image, "Recorded"));
        var sut = new CatalogPhotoCreditsApiClient(api.Client);
        var credit = new CatalogPhotoCreditDto
        {
            CreatorName = "Ana Souza",
            CreatorKind = CatalogPhotoCreditCreatorKind.Person,
            License = CatalogPhotoCreditLicense.CcBy
        };

        // Act
        var outcome = await sut.RecordCredit(Guid.Parse(Image), credit, entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"PUT {CreditRoute}");
        api.Body.ShouldContain("\"creatorName\":\"Ana Souza\"", StringComparison.Ordinal);
        api.Body.ShouldContain("\"creatorKind\":\"Person\"", StringComparison.Ordinal);
        api.Body.ShouldContain("\"license\":\"CcBy\"", StringComparison.Ordinal);
        outcome.ShouldSucceed().Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
    }

    [Fact]
    public async Task RecordCredit_rejects_a_missing_credit_before_sending()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.OK);
        var sut = new CatalogPhotoCreditsApiClient(api.Client);

        // Act
        Func<Task> action = async () => await sut.RecordCredit(Guid.Parse(Image), null!, entityTag: null, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        api.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("approve", CatalogPhotoCreditStatus.Approved)]
    [InlineData("publish", CatalogPhotoCreditStatus.Published)]
    [InlineData("withdraw", CatalogPhotoCreditStatus.Withdrawn)]
    public async Task Credit_transitions_post_to_their_own_route_and_read_the_new_status(string operation, CatalogPhotoCreditStatus status)
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogPhotoCreditJson.Review(Image, status.ToString()));
        var sut = new CatalogPhotoCreditsApiClient(api.Client);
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
        api.Request.ShouldBe($"POST {CreditRoute}/{operation}");
        api.HasContent.ShouldBeFalse();
        api.IfMatch.ShouldBe("\"7\"");
        outcome.ShouldSucceed().Status.ShouldBe(status);
    }

    [Fact]
    public async Task Credit_transitions_preserve_a_conflict_without_a_review()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.Conflict);
        var sut = new CatalogPhotoCreditsApiClient(api.Client);

        // Act
        var outcome = await sut.PublishCredit(Guid.Parse(Image), "\"2\"", TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired, "precondition_required", HttpOutcomeKind.Conflict, CreditRoute)]
    [InlineData(null, HttpStatusCode.Conflict, ApiProblemCodes.ConcurrencyConflict, HttpOutcomeKind.Conflict, CreditRoute)]
    [InlineData("\"3\"", HttpStatusCode.PreconditionFailed, "precondition_failed", HttpOutcomeKind.PreconditionFailed, null)]
    public async Task RecordCredit_tells_a_recorded_credit_from_a_changed_one(
        string? entityTag, HttpStatusCode answer, string code, HttpOutcomeKind expectedKind, string? expectedLocation)
    {
        // Arrange
        using var api = RecordedApi.Replying($$"""{"{{ApiProblemCodes.ExtensionName}}":"{{code}}"}""", answer);
        var sut = new CatalogPhotoCreditsApiClient(api.Client);

        // Act
        var outcome = await sut.RecordCredit(
            Guid.Parse(Image), new CatalogPhotoCreditDto { CreatorName = "Ana Souza" }, entityTag, TestContext.Current.CancellationToken);
        var location = outcome.Location?.OriginalString;

        // Assert
        api.IfMatch.ShouldBe(entityTag);
        outcome.Kind.ShouldBe(expectedKind);
        outcome.StatusCode.ShouldBe(answer);
        location.ShouldBe(expectedLocation);
    }
}
