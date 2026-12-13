using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class DocumentHoldsApiClientTests
{
    private const string HoldJson = """
        {
          "id":"33333333-3333-3333-3333-333333333333",
          "basis":"LegalClaim",
          "purposeCode":"PURPOSE-1",
          "authorityReference":"AUTH-1",
          "placedBy":"actor-1",
          "placedAt":"2026-10-01T09:00:00Z",
          "effectiveFrom":"2026-10-01T09:00:00Z",
          "reviewDueAt":"2027-01-01T09:00:00Z",
          "isRestraining":true
        }
        """;

    [Fact]
    public async Task PlaceHold_posts_the_codes_to_the_lineage_route_and_reads_the_created_hold()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        string? body = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            body = request.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            return ContractHttpClientTestHelper.JsonResponse(HoldJson, HttpStatusCode.Created);
        });
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();
        var dto = new CreateDocumentHoldDto
        {
            Id = Guid.CreateVersion7(),
            Basis = ContractConstants.DocumentHoldBasisLegalClaim,
            PurposeCode = "PURPOSE-1",
            AuthorityReference = "AUTH-1",
            ReviewDueAt = DateTimeOffset.Parse("2027-01-01T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture)
        };

        // Act
        var outcome = await sut.PlaceHold(documentId, dto, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value!.Basis.ShouldBe("LegalClaim");
        captured!.Method.ShouldBe(HttpMethod.Post);
        captured.RequestUri!.PathAndQuery.ShouldBe($"/api/v1/documents/{documentId}/holds");
        body!.ShouldContain($"\"id\":\"{dto.Id}\"", StringComparison.Ordinal);
        body!.ShouldContain("\"authorityReference\":\"AUTH-1\"", StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListHolds_reads_every_hold_of_the_lineage()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse($"[{HoldJson}]", HttpStatusCode.OK));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ListHolds(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Value.ShouldNotBeNull().ShouldHaveSingleItem().IsRestraining.ShouldBeTrue();
    }

    [Fact]
    public async Task ReleaseHold_posts_the_identifier_and_reason_code_to_the_release_route()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        string? body = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            body = request.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
            return ContractHttpClientTestHelper.JsonResponse(HoldJson, HttpStatusCode.OK);
        });
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();
        var holdId = Guid.CreateVersion7();
        var requestId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.ReleaseHold(documentId, holdId, new ReleaseDocumentHoldDto { Id = requestId, ReasonCode = "CLAIM-CLOSED" }, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        captured!.RequestUri!.PathAndQuery.ShouldBe($"/api/v1/documents/{documentId}/holds/{holdId}/release");
        body.ShouldBe($$"""{"id":"{{requestId}}","reasonCode":"CLAIM-CLOSED"}""");
    }

    [Fact]
    public async Task ReleaseHold_maps_a_second_release_to_a_conflict_outcome()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse("{}", HttpStatusCode.Conflict));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ReleaseHold(Guid.CreateVersion7(), Guid.CreateVersion7(), new ReleaseDocumentHoldDto { Id = Guid.CreateVersion7(), ReasonCode = "X" }, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
    }

    [Fact]
    public async Task ApproveHoldRelease_posts_without_a_body_to_the_approval_route_and_reads_the_released_hold()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            return ContractHttpClientTestHelper.JsonResponse(HoldJson.Replace("\"isRestraining\":true", "\"isRestraining\":false", StringComparison.Ordinal), HttpStatusCode.OK);
        });
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();
        var holdId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.ApproveHoldRelease(documentId, holdId, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().IsRestraining.ShouldBeFalse();
        var request = captured.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri!.PathAndQuery.ShouldBe($"/api/v1/documents/{documentId}/holds/{holdId}/release/approve");
        request.Content.ShouldBeNull();
    }

    [Fact]
    public async Task ApproveHoldRelease_maps_a_self_approval_refusal_to_a_conflict_outcome()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse("{}", HttpStatusCode.Conflict));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ApproveHoldRelease(Guid.CreateVersion7(), Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task WithdrawHoldRelease_posts_without_a_body_to_the_withdrawal_route_and_reads_the_kept_hold()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            return ContractHttpClientTestHelper.JsonResponse(HoldJson, HttpStatusCode.OK);
        });
        var sut = new DocumentsApiClient(httpClient);
        var documentId = Guid.CreateVersion7();
        var holdId = Guid.CreateVersion7();

        // Act
        var outcome = await sut.WithdrawHoldRelease(documentId, holdId, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var kept = outcome.Value.ShouldNotBeNull();
        kept.IsRestraining.ShouldBeTrue();
        kept.PendingRelease.ShouldBeNull();
        var request = captured.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Post);
        var requestUri = request.RequestUri.ShouldNotBeNull();
        requestUri.PathAndQuery.ShouldBe($"/api/v1/documents/{documentId}/holds/{holdId}/release/withdraw");
        request.Content.ShouldBeNull();
    }

    [Fact]
    public async Task WithdrawHoldRelease_maps_a_hold_without_a_pending_request_to_a_conflict_outcome()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse("{}", HttpStatusCode.Conflict));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.WithdrawHoldRelease(Guid.CreateVersion7(), Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task ListHoldOverview_sends_only_the_given_filters_escaped_and_reads_the_page()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            return ContractHttpClientTestHelper.JsonResponse(
                $$"""{"items":[{"lineageId":"44444444-4444-4444-4444-444444444444","documentId":"55555555-5555-5555-5555-555555555555","hold":{{HoldJson}}},{"lineageId":"66666666-6666-6666-6666-666666666666","documentId":null,"hold":{{HoldJson}}}],"page":2,"pageSize":10,"hasMore":true}""",
                HttpStatusCode.OK);
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ListHoldOverview(new DocumentHoldOverviewQuery("OverdueReview", "LegalClaim", null, 2, 10), TestContext.Current.CancellationToken);

        // Assert
        var requestUri = captured.ShouldNotBeNull().RequestUri.ShouldNotBeNull();
        var page = outcome.Value.ShouldNotBeNull();
        requestUri.PathAndQuery.ShouldBe("/api/v1/documents/holds?state=OverdueReview&basis=LegalClaim&page=2&pageSize=10");
        page.HasMore.ShouldBeTrue();
        page.IsLineageRestrained.ShouldBeNull();
        page.Items.Count.ShouldBe(2);
        page.Items[0].DocumentId.ShouldBe(Guid.Parse("55555555-5555-5555-5555-555555555555"));
        page.Items[1].DocumentId.ShouldBeNull();
    }

    [Fact]
    public async Task Lineage_overview_sends_the_document_ID_and_reads_the_scope_wide_restraining_state()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        string? uri = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            uri = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse(
                """{"items":[],"page":2,"pageSize":25,"hasMore":false,"isLineageRestrained":true}""");
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var result = await sut.ListHoldOverview(new DocumentHoldOverviewQuery(Page: 2) { DocumentId = documentId }, TestContext.Current.CancellationToken);

        // Assert
        uri.ShouldBe($"/api/v1/documents/holds?documentId={documentId:D}&page=2&pageSize=25");
        result.Value.ShouldNotBeNull().IsLineageRestrained.ShouldBe(true);
    }

    [Fact]
    public async Task ListHoldOverview_sends_the_release_lower_bound_as_an_escaped_round_trip_instant()
    {
        // Arrange
        string? uri = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            uri = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse("""{"items":[],"page":1,"pageSize":25,"hasMore":false}""");
        });
        var sut = new DocumentsApiClient(httpClient);
        var query = new DocumentHoldOverviewQuery("Released", ReleasedSince: new DateTimeOffset(2026, 12, 1, 8, 30, 0, TimeSpan.FromHours(-3)));

        // Act
        var result = await sut.ListHoldOverview(query, TestContext.Current.CancellationToken);

        // Assert
        uri.ShouldBe("/api/v1/documents/holds?state=Released&releasedSince=2026-12-01T08%3A30%3A00.0000000-03%3A00&page=1&pageSize=25");
        result.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        result.Value.ShouldNotBeNull().Items.ShouldBeEmpty();
    }
}
