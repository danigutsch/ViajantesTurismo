using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Media;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class PhotoCreditEndpointTests
{
    [Fact]
    public async Task A_sole_admin_records_approves_publishes_and_withdraws_a_credit_with_an_audit_trail()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("sole-admin", ct);

        // Act
        using var recorded = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);
        using var approved = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "approve", "\"1\"", ct);
        using var published = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "publish", "\"2\"", ct);
        using var withdrawn = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "withdraw", "\"3\"", ct);
        using var read = await scenario.Admin.GetAsync(PhotoCreditRequests.Address(scenario.ImageId), ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        approved.StatusCode.ShouldBe(HttpStatusCode.OK);
        published.StatusCode.ShouldBe(HttpStatusCode.OK);
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.ShouldNotBeStored();
        var body = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);
        var review = body.ShouldNotBeNull();
        review.ImageId.ShouldBe(scenario.ImageId);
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
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("operator", ct);
        using var operatorClient = scenario.ClientAs("Operator");
        using var request = new HttpRequestMessage(new HttpMethod(method), PhotoCreditRequests.Address(scenario.ImageId, transition))
        {
            Content = method == "PUT" ? JsonContent.Create(PhotoCreditRequests.Credit()) : null,
        };

        // Act
        using var response = await operatorClient.SendAsync(request, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        scenario.Credits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_anonymous_caller_cannot_read_a_photo_credit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("anonymous", ct);
        using var anonymous = scenario.Anonymous();

        // Act
        using var response = await anonymous.GetAsync(PhotoCreditRequests.Address(scenario.ImageId), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Recording_a_credit_for_an_unknown_image_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = PhotoCreditScenario.WithoutPhoto();

        // Act
        using var response = await PhotoCreditRequests.Record(scenario.Admin, Guid.CreateVersion7(), PhotoCreditRequests.Credit(), ifMatch: null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reading_an_unrecorded_credit_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("unrecorded", ct);

        // Act
        using var response = await scenario.Admin.GetAsync(PhotoCreditRequests.Address(scenario.ImageId), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Publishing_before_approval_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("conflict", ct);
        using var recorded = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);

        // Act
        using var response = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "publish", "\"1\"", ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        scenario.Credits.AuditRecords.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_relative_source_address_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("invalid", ct);
        var credit = PhotoCreditRequests.Credit() with
        {
            SourceUrl = new Uri("/photos/serra", UriKind.Relative),
        };

        // Act
        using var response = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, credit, ifMatch: null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadAsStringAsync(ct);
        problem.ShouldContain("SourceUrl", StringComparison.OrdinalIgnoreCase);
        scenario.Credits.AuditRecords.ShouldBeEmpty();
    }
}
