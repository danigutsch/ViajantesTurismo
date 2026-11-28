using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

/// <summary>Verifies the typed client for the existing Catalog workflow wake lookup.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
[TestScope(TestScope.Component)]
public sealed class CatalogGalleryWorkflowPendingWakeApiClientTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reads_pending_wake_metadata_for_the_exact_workflow(bool hasWakes)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var workflowId = Guid.CreateVersion7();
        var originalWakeId = Guid.CreateVersion7();
        var bootstrapWakeId = Guid.CreateVersion7();
        var recordedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        CatalogGalleryPendingWakeDeliveryDto[] knownWakes =
        [
            new(originalWakeId, recordedAt, 0, null, null),
            new(bootstrapWakeId, recordedAt.AddMinutes(1), 2, recordedAt.AddMinutes(2), recordedAt.AddMinutes(3))
        ];
        CatalogGalleryPendingWakeDeliveryDto[] expected = hasWakes ? knownWakes : [];
        var body = hasWakes
            ? $$"""
                [
                  {"eventId":"{{originalWakeId:D}}","recordedAt":"1970-01-02T00:00:00Z","failedAttempts":0,"lastAttemptAt":null,"nextAttemptAt":null},
                  {"eventId":"{{bootstrapWakeId:D}}","recordedAt":"1970-01-02T00:01:00Z","failedAttempts":2,
                   "lastAttemptAt":"1970-01-02T00:02:00Z","nextAttemptAt":"1970-01-02T00:03:00Z"}
                ]
                """
            : "[]";
        HttpMethod? method = null;
        string? path = null;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse(body);
        });
        var sut = new CatalogGalleryOperationsApiClient(client);

        // Act
        var outcome = await sut.ReadPendingWakesByWorkflow(workflowId, ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.StatusCode.ShouldBe(HttpStatusCode.OK);
        var wakes = outcome.Value.ShouldNotBeNull().ToArray();
        wakes.ShouldBe(expected);
        method.ShouldBe(HttpMethod.Get);
        path.ShouldBe($"/api/v1/catalog/operations/gallery/workflows/{workflowId:D}/pending-wakes");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rejects_success_bodies_with_impossible_wake_sets(bool exceedsRowLimit)
    {
        // Arrange
        const string first = "11111111-1111-1111-1111-111111111111";
        const string second = "22222222-2222-2222-2222-222222222222";
        const string third = "33333333-3333-3333-3333-333333333333";
        string[] ids = exceedsRowLimit ? [first, second, third] : [first, first];
        var rows = ids.Select(static id => $$"""
            {"eventId":"{{id}}","recordedAt":"1970-01-02T00:00:00Z","failedAttempts":0,"lastAttemptAt":null,"nextAttemptAt":null}
            """);
        var body = $"[{string.Join(",", rows)}]";
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body));
        var sut = new CatalogGalleryOperationsApiClient(client);
        var workflowId = Guid.CreateVersion7();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = await sut.ReadPendingWakesByWorkflow(workflowId, ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.StatusCode.ShouldBe(HttpStatusCode.OK);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("[null]")]
    [InlineData("""
        [{"eventId":"00000000-0000-0000-0000-000000000000","recordedAt":"1970-01-02T00:00:00Z","failedAttempts":0,
          "lastAttemptAt":null,"nextAttemptAt":null}]
        """)]
    public async Task Rejects_success_bodies_with_missing_wake_identity(string body)
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body));
        var sut = new CatalogGalleryOperationsApiClient(client);
        var workflowId = Guid.CreateVersion7();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = await sut.ReadPendingWakesByWorkflow(workflowId, ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.StatusCode.ShouldBe(HttpStatusCode.OK);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HttpOutcomeKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    public async Task Preserves_the_catalog_authorization_outcome(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new CatalogGalleryOperationsApiClient(client);
        var workflowId = Guid.CreateVersion7();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = await sut.ReadPendingWakesByWorkflow(workflowId, ct);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }
}
