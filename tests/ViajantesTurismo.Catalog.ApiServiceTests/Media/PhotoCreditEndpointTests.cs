using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Media;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class PhotoCreditEndpointTests
{
    [Fact]
    public async Task A_sole_admin_records_approves_publishes_and_withdraws_a_credit_with_an_audit_trail()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("sole-admin", "Caption", "Legacy", "Legacy", ct);
        using var admin = scope.CreateCatalogCaller("Admin");

        // Act
        using var recorded = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(), ct);
        using var approved = await PhotoCreditRequests.Transition(admin, imageId, "approve", ct);
        using var published = await PhotoCreditRequests.Transition(admin, imageId, "publish", ct);
        using var withdrawn = await PhotoCreditRequests.Transition(admin, imageId, "withdraw", ct);
        using var read = await admin.GetAsync(PhotoCreditRequests.Address(imageId), ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        approved.StatusCode.ShouldBe(HttpStatusCode.OK);
        published.StatusCode.ShouldBe(HttpStatusCode.OK);
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var body = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);
        var review = body.ShouldNotBeNull();
        review.ImageId.ShouldBe(imageId);
        review.Status.ShouldBe(CatalogPhotoCreditStatus.Withdrawn);
        review.Credit.WorkTitle.ShouldBe("Por do sol na Serra");
        review.Audit.Select(entry => entry.Operation).ShouldBe([
            CatalogPhotoCreditOperation.Record,
            CatalogPhotoCreditOperation.Approve,
            CatalogPhotoCreditOperation.Publish,
            CatalogPhotoCreditOperation.Withdraw,
        ]);
        review.Audit.ShouldAllSatisfy(entry => entry.ActorId.ShouldBe("test-user"));
    }

    [Theory]
    [InlineData("GET", null)]
    [InlineData("PUT", null)]
    [InlineData("POST", "approve")]
    [InlineData("POST", "publish")]
    [InlineData("POST", "withdraw")]
    public async Task An_operator_cannot_read_or_change_a_photo_credit(string method, string? transition)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("operator", "Caption", "Legacy", "Legacy", ct);
        using var operatorClient = scope.CreateCatalogCaller("Operator");
        using var request = new HttpRequestMessage(new HttpMethod(method), PhotoCreditRequests.Address(imageId, transition))
        {
            Content = method == "PUT" ? JsonContent.Create(PhotoCreditRequests.Credit()) : null,
        };

        // Act
        using var response = await operatorClient.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        scope.PhotoCredits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_anonymous_caller_cannot_read_a_photo_credit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("anonymous", "Caption", "Legacy", "Legacy", ct);
        using var anonymous = scope.CreateDirectCatalogCaller(IPAddress.Loopback);

        // Act
        using var response = await anonymous.GetAsync(PhotoCreditRequests.Address(imageId), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Recording_a_credit_for_an_unknown_image_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        using var admin = scope.CreateCatalogCaller("Admin");

        // Act
        using var response = await PhotoCreditRequests.Record(admin, Guid.CreateVersion7(), PhotoCreditRequests.Credit(), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reading_an_unrecorded_credit_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("unrecorded", "Caption", "Legacy", "Legacy", ct);
        using var admin = scope.CreateCatalogCaller("Admin");

        // Act
        using var response = await admin.GetAsync(PhotoCreditRequests.Address(imageId), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Publishing_before_approval_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("conflict", "Caption", "Legacy", "Legacy", ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        using var recorded = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(), ct);

        // Act
        using var response = await PhotoCreditRequests.Transition(admin, imageId, "publish", ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        scope.PhotoCredits.AuditRecords.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_relative_source_address_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("invalid", "Caption", "Legacy", "Legacy", ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        var credit = PhotoCreditRequests.Credit() with
        {
            SourceUrl = new Uri("/photos/serra", UriKind.Relative),
        };

        // Act
        using var response = await PhotoCreditRequests.Record(admin, imageId, credit, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadAsStringAsync(ct);
        problem.ShouldContain("SourceUrl", StringComparison.OrdinalIgnoreCase);
        scope.PhotoCredits.AuditRecords.ShouldBeEmpty();
    }
}
