using System.Text.Json;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Preconditions;

/// <summary>Verifies which version a change of a stored photo credit has to name.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class PhotoCreditPreconditionEndpointTests
{
    [Theory]
    [InlineData(null, null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData(null, "stale", HttpStatusCode.BadRequest, PreconditionProblems.InvalidIfMatchCode)]
    [InlineData(null, "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData("approve", null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData("approve", "stale", HttpStatusCode.BadRequest, PreconditionProblems.InvalidIfMatchCode)]
    [InlineData("approve", "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData("publish", "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData("withdraw", null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData("withdraw", "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    public async Task A_change_that_does_not_name_the_stored_version_changes_nothing(
        string? step, string? ifMatch, HttpStatusCode expectedStatus, string expectedCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("precondition", "Caption", ct);
        using var admin = scope.CreateCatalogCaller("Admin");
        using var recorded = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);

        // Act
        using var change = step is null
            ? await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit("Bruno Costa"), ifMatch, ct)
            : await PhotoCreditRequests.Transition(admin, imageId, step, ifMatch, ct);
        var problem = await change.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var read = await admin.GetAsync(PhotoCreditRequests.Address(imageId), ct);
        var stored = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);

        // Assert
        change.StatusCode.ShouldBe(expectedStatus);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(expectedCode);
        stored.ShouldNotBeNull().Credit.CreatorName.ShouldBe("Ana Silva");
        stored.Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
        stored.Audit.ShouldHaveSingleItem();
        read.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(ConditionalRequests.FirstVersion);
    }

    [Fact]
    public async Task A_credit_that_is_not_recorded_has_no_version_to_revise()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("unrecorded-version", "Caption", ct);
        using var admin = scope.CreateCatalogCaller("Admin");

        // Act
        using var change = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(), ConditionalRequests.FirstVersion, ct);

        // Assert
        change.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        scope.PhotoCredits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task Each_change_returns_the_entity_tag_that_the_next_change_names()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto("entity-tags", "Caption", ct);
        using var admin = scope.CreateCatalogCaller("Admin");

        // Act
        using var recorded = await PhotoCreditRequests.Record(admin, imageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);
        using var approved = await PhotoCreditRequests.Transition(admin, imageId, "approve", recorded.Headers.ETag?.ToString(), ct);
        using var published = await PhotoCreditRequests.Transition(admin, imageId, "publish", approved.Headers.ETag?.ToString(), ct);
        using var withdrawn = await PhotoCreditRequests.Transition(admin, imageId, "withdraw", published.Headers.ETag?.ToString(), ct);

        // Assert
        new[] { recorded, approved, published, withdrawn }.Select(response => response.Headers.ETag?.ToString())
            .ShouldBe(["\"1\"", "\"2\"", "\"3\"", "\"4\""]);
    }
}
