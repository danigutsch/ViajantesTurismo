using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies how the photo credit routes answer recorded, rejected and unattributable changes.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogPhotoCreditEndpointTests
{
    [Fact]
    public async Task A_recorded_credit_can_be_read_back_with_its_audit_entry()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var recorded = await client.PutAsJsonAsync(
            PhotoCreditEndpointTestData.Address(image.Id), PhotoCreditEndpointTestData.Credit(), ct);
        using var read = await client.GetAsync(PhotoCreditEndpointTestData.Address(image.Id), ct);
        var review = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        review.ShouldNotBeNull().Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
        review.Credit.CreatorName.ShouldBe("Ana Silva");
        var entry = review.Audit.ShouldHaveSingleItem();
        entry.Operation.ShouldBe(CatalogPhotoCreditOperation.Record);
        entry.ActorId.ShouldBe("test-user");
    }

    [Fact]
    public async Task Reading_a_credit_that_was_never_recorded_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(PhotoCreditEndpointTestData.Address(image.Id), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Recording_a_credit_for_an_unknown_image_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            PhotoCreditEndpointTestData.Address(Guid.CreateVersion7()), PhotoCreditEndpointTestData.Credit(), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_relative_source_address_is_a_validation_problem_on_that_field()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();
        var credit = PhotoCreditEndpointTestData.Credit() with
        {
            SourceUrl = new Uri("/photos/serra", UriKind.Relative)
        };

        // Act
        using var response = await client.PutAsJsonAsync(PhotoCreditEndpointTestData.Address(image.Id), credit, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("SourceUrl").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task A_credit_without_a_creator_name_is_a_validation_problem_and_is_not_recorded()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            PhotoCreditEndpointTestData.Address(image.Id), PhotoCreditEndpointTestData.Credit(creatorName: " "), ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var read = await client.GetAsync(PhotoCreditEndpointTestData.Address(image.Id), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("CreatorName")[0].GetString().ShouldBe("The credit name is required.");
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(null, "publish", "content_credit_not_approved", "Only an approved content credit can be published.", CatalogPhotoCreditStatus.Recorded)]
    [InlineData("approve", "approve", "content_credit_not_awaiting_approval", "Only a recorded content credit can be approved.", CatalogPhotoCreditStatus.Approved)]
    [InlineData("withdraw", "withdraw", "content_credit_withdrawn", "The content credit is already withdrawn.", CatalogPhotoCreditStatus.Withdrawn)]
    public async Task A_step_that_the_credit_does_not_allow_says_why_and_changes_nothing(
        string? completed, string step, string expectedCode, string expectedDetail, CatalogPhotoCreditStatus expectedStatus)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();
        using var recorded = await client.PutAsJsonAsync(
            PhotoCreditEndpointTestData.Address(image.Id), PhotoCreditEndpointTestData.Credit(), ct);
        var current = recorded.Headers.ETag?.ToString();
        if (completed is not null)
        {
            using var done = await client.PostIfMatch(PhotoCreditEndpointTestData.Address(image.Id, completed), current, ct);
            done.EnsureSuccessStatusCode();
            current = done.Headers.ETag?.ToString();
        }

        // Act
        using var response = await client.PostIfMatch(PhotoCreditEndpointTestData.Address(image.Id, step), current, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var read = await client.GetAsync(PhotoCreditEndpointTestData.Address(image.Id), ct);
        var review = await read.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("code").GetString().ShouldBe(expectedCode);
        problem.GetProperty("detail").GetString().ShouldBe(expectedDetail);
        review.ShouldNotBeNull().Status.ShouldBe(expectedStatus);
    }

    [Theory]
    [InlineData("PUT", null, null)]
    [InlineData("PUT", null, "")]
    [InlineData("POST", "approve", null)]
    [InlineData("POST", "approve", "")]
    [InlineData("POST", "publish", null)]
    [InlineData("POST", "withdraw", null)]
    public async Task Credit_changes_refuse_a_caller_whose_token_names_no_subject(string method, string? transition, string? subject)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var image = await scenario.AddReadyImage(ct);
        scenario.AuthenticateCallersAs(subject);
        using var client = scenario.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), PhotoCreditEndpointTestData.Address(image.Id, transition))
        {
            Content = method == "PUT" ? JsonContent.Create(PhotoCreditEndpointTestData.Credit()) : null
        };

        // Act
        using var response = await client.SendAsync(request, ct);
        using var read = await client.GetAsync(PhotoCreditEndpointTestData.Address(image.Id), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
