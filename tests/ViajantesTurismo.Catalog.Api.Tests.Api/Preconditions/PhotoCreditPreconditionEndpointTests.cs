using System.Text.Json;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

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
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("precondition", ct);
        using var recorded = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);

        // Act
        using var change = step is null
            ? await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit("Bruno Costa"), ifMatch, ct)
            : await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, step, ifMatch, ct);
        var problem = await change.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var read = await scenario.Admin.GetAsync(PhotoCreditRequests.Address(scenario.ImageId), ct);
        var stored = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);

        // Assert
        change.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldHaveProblemCode(expectedCode);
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
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("unrecorded-version", ct);

        // Act
        using var change = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit(), ConditionalRequests.FirstVersion, ct);

        // Assert
        change.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        scenario.Credits.AuditRecords.ShouldBeEmpty();
    }

    [Fact]
    public async Task Each_change_returns_the_entity_tag_that_the_next_change_names()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PhotoCreditScenario.UnrecordedPhoto("entity-tags", ct);

        // Act
        using var recorded = await PhotoCreditRequests.Record(scenario.Admin, scenario.ImageId, PhotoCreditRequests.Credit(), ifMatch: null, ct);
        using var approved = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "approve", recorded.Headers.ETag?.ToString(), ct);
        using var published = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "publish", approved.Headers.ETag?.ToString(), ct);
        using var withdrawn = await PhotoCreditRequests.Transition(scenario.Admin, scenario.ImageId, "withdraw", published.Headers.ETag?.ToString(), ct);

        // Assert
        new[] { recorded, approved, published, withdrawn }.Select(response => response.Headers.ETag?.ToString())
            .ShouldBe(["\"1\"", "\"2\"", "\"3\"", "\"4\""]);
    }
}
