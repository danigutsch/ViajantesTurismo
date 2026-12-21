using System.Text.Json;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class DocumentHoldEndpointTests
{
    [Theory]
    [InlineData("Admin", HttpStatusCode.Created)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_place_a_hold(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);
        using var content = DocumentHoldRequests.ValidPlacementContent();

        // Act
        using var response = await api.Client.PostAsync(api.HoldsRoute, content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
        api.Holds.Holds.Count.ShouldBe(expected == HttpStatusCode.Created ? 1 : 0);
    }

    [Theory]
    [InlineData("Admin", HttpStatusCode.OK)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_list_holds(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);

        // Act
        using var response = await api.Client.GetAsync(api.HoldsRoute, TestContext.Current.CancellationToken);
        using var page = await api.Client.GetAsync(new Uri($"/api/v1/documents/holds?documentId={api.DocumentId}", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
        page.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task A_scoped_page_rejects_invalid_or_unknown_documents_without_echoing_the_input()
    {
        // Arrange
        const string marker = "invalid-document-key";
        await using var api = DocumentHoldScenario.Create();
        var ct = TestContext.Current.CancellationToken;

        // Act
        using var invalid = await api.Client.GetAsync(new Uri($"/api/v1/documents/holds?documentId={marker}", UriKind.Relative), ct);
        var body = await invalid.Content.ReadAsStringAsync(ct);
        using var unknown = await api.Client.GetAsync(new Uri($"/api/v1/documents/holds?documentId={Guid.CreateVersion7()}", UriKind.Relative), ct);

        // Assert
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        body.ShouldNotContain(marker, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_release_a_hold(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);
        using var content = DocumentHoldRequests.Release();

        // Act
        using var response = await api.Client.PostAsync(api.HoldRoute(Guid.CreateVersion7(), "release"), content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task The_placing_and_releasing_actor_come_from_the_principal_not_the_body()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        const string forged = """{"id":"01980000-0000-7000-8000-000000000003","basis":"LegalClaim","purposeCode":"purpose.claim-001","authorityReference":"authority:case-0001","reviewDueAt":"2999-01-01T00:00:00Z","placedBy":"forged-actor"}""";
        var holdId = await api.PlaceHold(TestContext.Current.CancellationToken, forged);
        using var releaseContent = DocumentHoldRequests.Json($$"""{"id":"{{Guid.CreateVersion7()}}","reasonCode":"reason.case-closed","releasedBy":"forged-actor"}""");

        // Act
        using var releaseResponse = await api.Client.PostAsync(api.HoldRoute(holdId, "release"), releaseContent, TestContext.Current.CancellationToken);

        // Assert
        releaseResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var hold = api.Holds.Holds.ShouldHaveSingleItem();
        hold.PlacedBy.ShouldBe("test-user");
        hold.ReleasedBy.ShouldBe("test-user");
    }

    [Fact]
    public async Task A_second_release_returns_a_conflict_problem()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await api.PlaceHold(ct);
        await api.RequestRelease(holdId, ct);
        using var secondContent = DocumentHoldRequests.Release();

        // Act
        using var secondRelease = await api.Client.PostAsync(api.HoldRoute(holdId, "release"), secondContent, ct);

        // Assert
        secondRelease.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("99")]
    [InlineData("legalclaim")]
    [InlineData("LegalClaim,Investigation")]
    public async Task A_basis_that_is_not_an_exact_member_name_is_rejected(string basis)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        using var content = DocumentHoldRequests.Placement(basis, "purpose.claim-001", "authority:case-0001");

        // Act
        using var response = await api.Client.PostAsync(api.HoldsRoute, content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        api.Holds.Holds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_rejected_request_does_not_echo_the_submitted_content()
    {
        // Arrange
        const string marker = "SYNTHETIC jane.doe@example.invalid";
        await using var api = DocumentHoldScenario.Create();
        using var content = DocumentHoldRequests.Placement("LegalClaim", marker, "authority:case-0001");

        // Act
        using var response = await api.Client.PostAsync(api.HoldsRoute, content, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        text.ShouldNotContain("jane.doe", StringComparison.Ordinal);
        text.ShouldNotContain("SYNTHETIC", StringComparison.Ordinal);
        api.Holds.Holds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Place_and_release_each_audit_once_with_the_principal_and_no_request_text()
    {
        // Arrange
        const string marker = "SYNTHETIC-jane-doe-marker";
        var auditStore = new CapturingDocumentAuditStore();
        await using var api = DocumentHoldScenario.Create(audits: auditStore);
        var holdId = await api.PlaceHold(
            TestContext.Current.CancellationToken,
            $$"""{"id":"01980000-0000-7000-8000-000000000003","basis":"LegalClaim","purposeCode":"purpose.{{marker}}","authorityReference":"authority:{{marker}}","reviewDueAt":"2999-01-01T00:00:00Z"}""");
        using var releaseContent = DocumentHoldRequests.Release($"reason.{marker}");

        // Act
        using var releaseResponse = await api.Client.PostAsync(api.HoldRoute(holdId, "release"), releaseContent, TestContext.Current.CancellationToken);

        // Assert
        releaseResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        auditStore.Records.Select(record => record.Operation).ShouldBe([DocumentAuditOperation.PlaceHold, DocumentAuditOperation.ReleaseHold]);
        auditStore.Records.All(record => record.ActorId == "test-user" && record.HoldId == holdId && record.Outcome == DocumentAuditOutcome.Succeeded).ShouldBeTrue();
        var rendered = string.Join(' ', auditStore.Records.SelectMany(record => typeof(DocumentAuditRecord).GetProperties().Select(property => property.GetValue(record)?.ToString())));
        rendered.ShouldNotContain("marker", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_forbidden_hold_request_adds_no_hold_and_no_audit_record()
    {
        // Arrange
        var auditStore = new CapturingDocumentAuditStore();
        await using var api = DocumentHoldScenario.Create("Operator", audits: auditStore);
        using var content = DocumentHoldRequests.ValidPlacementContent();

        // Act
        using var response = await api.Client.PostAsync(api.HoldsRoute, content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        api.Holds.Holds.ShouldBeEmpty();
        auditStore.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_created_hold_is_returned_at_the_location_of_the_201_response()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        using var content = DocumentHoldRequests.ValidPlacementContent();
        using var created = await api.Client.PostAsync(api.HoldsRoute, content, TestContext.Current.CancellationToken);

        // Act
        using var response = await api.Client.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        // Assert
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        created.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/v1/documents/{api.DocumentId}/holds/{api.Holds.Holds.ShouldHaveSingleItem().Id}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Admin", HttpStatusCode.NotFound)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_read_one_hold(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);

        // Act
        using var response = await api.Client.GetAsync(api.HoldRoute(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task A_hold_of_another_document_is_not_found_without_echoing_IDs()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        var otherDocumentId = Guid.CreateVersion7();
        var holdId = Guid.CreateVersion7();

        // Act
        using var unknown = await api.Client.GetAsync(api.HoldRoute(holdId), TestContext.Current.CancellationToken);
        using var wrongDocument = await api.Client.GetAsync(new Uri($"/api/v1/documents/{otherDocumentId}/holds/{holdId}", UriKind.Relative), TestContext.Current.CancellationToken);
        var text = await unknown.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        wrongDocument.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        text.ShouldNotContain(holdId.ToString(), StringComparison.OrdinalIgnoreCase);
        text.ShouldNotContain(api.DocumentId.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Admin", HttpStatusCode.OK)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_read_the_hold_overview(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);

        // Act
        using var response = await api.Client.GetAsync(new Uri("/api/v1/documents/holds", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task The_overview_filters_by_state_and_basis_and_returns_codes_and_IDs_only()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();
        using var legalBody = DocumentHoldRequests.ValidPlacementContent();
        using var legal = await api.Client.PostAsync(api.HoldsRoute, legalBody, TestContext.Current.CancellationToken);
        using var investigationBody = DocumentHoldRequests.Json(
            DocumentHoldRequests.ValidPlacement.Replace("LegalClaim", "Investigation", StringComparison.Ordinal).Replace("000000000003", "000000000004", StringComparison.Ordinal));
        using var investigation = await api.Client.PostAsync(api.HoldsRoute, investigationBody, TestContext.Current.CancellationToken);

        // Act
        using var all = await api.Client.GetAsync(new Uri("/api/v1/documents/holds?state=Active&basis=Investigation&page=1&pageSize=10", UriKind.Relative), TestContext.Current.CancellationToken);
        using var overdue = await api.Client.GetAsync(new Uri("/api/v1/documents/holds?state=OverdueReview", UriKind.Relative), TestContext.Current.CancellationToken);
        var allJson = await all.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var overdueJson = await overdue.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        legal.StatusCode.ShouldBe(HttpStatusCode.Created);
        investigation.StatusCode.ShouldBe(HttpStatusCode.Created);
        all.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(allJson);
        var item = document.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("hold").GetProperty("basis").GetString().ShouldBe("Investigation");
        item.GetProperty("documentId").GetGuid().ShouldBe(api.DocumentId);
        document.RootElement.GetProperty("hasMore").GetBoolean().ShouldBeFalse();
        using var overdueDocument = JsonDocument.Parse(overdueJson);
        overdueDocument.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Theory]
    [InlineData("state=SYNTHETIC_jane.doe")]
    [InlineData("state=active")]
    [InlineData("basis=SYNTHETIC_jane.doe")]
    [InlineData("basis=1")]
    [InlineData("releasedSince=SYNTHETIC_jane.doe")]
    [InlineData("releasedSince=2026-10-31")]
    [InlineData("page=SYNTHETIC_jane.doe")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=SYNTHETIC_jane.doe")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=99999999999")]
    public async Task Invalid_overview_filters_are_rejected_as_problems_without_echoing_input(string query)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create();

        // Act
        using var response = await api.Client.GetAsync(new Uri($"/api/v1/documents/holds?{query}", UriKind.Relative), TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        text.ShouldNotContain("SYNTHETIC", StringComparison.Ordinal);
        text.ShouldNotContain("99999999999", StringComparison.Ordinal);
    }
}
