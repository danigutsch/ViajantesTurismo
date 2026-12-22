using System.Web;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[TestScope(TestScope.Component)]
public sealed class MessagingSearchFilterApiClientTests
{
    private const string Workflow = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";
    private const string EmptyPage = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""";

    [Fact]
    public async Task Workflow_and_consumer_filters_are_sent_as_exact_query_values()
    {
        // Arrange
        using var api = RecordedApi.Replying(EmptyPage);
        var sut = new MessagingHealthApiClient(api.Client);
        var workflow = Guid.Parse(Workflow);

        // Act
        var pages = await DeliveryPageOutcomes.Read(
            sut,
            new CatalogDeliveryFilters { WorkflowCorrelationId = workflow, Consumer = "catalog" },
            new OutboxDeliveryFilters { WorkflowCorrelationId = workflow },
            TestContext.Current.CancellationToken);

        // Assert
        pages.ShouldBothBeOfKind(HttpOutcomeKind.Succeeded);
        var deliveryQuery = HttpUtility.ParseQueryString(api.Requests[0].Query);
        var outboxQuery = HttpUtility.ParseQueryString(api.Requests[1].Query);
        deliveryQuery["correlationId"].ShouldBe(Workflow);
        deliveryQuery["consumer"].ShouldBe("catalog");
        outboxQuery["correlationId"].ShouldBe(Workflow);
        outboxQuery["consumer"].ShouldBeNull();
    }

    [Theory]
    [InlineData(""","workflowCorrelationId":"11111111-1111-1111-1111-111111111111" """)]
    [InlineData("")]
    public async Task Rows_outside_the_requested_workflow_are_malformed(string workflowField)
    {
        // Arrange
        var body = $$"""
            {"rows":[{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"fixture-event","eventType":"TourChanged",
                      "recordedAt":"2026-11-25T10:30:00Z","attempts":1,"lastAttemptAt":null,"nextAttemptAt":null,"terminalAt":null{{workflowField}}}],
             "nextRecordedAt":null,"nextStorageId":null}
            """;
        using var api = RecordedApi.Replying(body);
        var sut = new MessagingHealthApiClient(api.Client);
        var workflow = Guid.Parse(Workflow);

        // Act
        var pages = await DeliveryPageOutcomes.Read(
            sut,
            new CatalogDeliveryFilters { WorkflowCorrelationId = workflow },
            new OutboxDeliveryFilters { WorkflowCorrelationId = workflow },
            TestContext.Current.CancellationToken);

        // Assert
        pages.ShouldBothBeOfKind(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task Rows_in_the_requested_workflow_are_accepted()
    {
        // Arrange
        const string body = $$"""
            {"rows":[{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"fixture-event","eventType":"TourChanged",
                      "workflowCorrelationId":"{{Workflow}}","recordedAt":"2026-11-25T10:30:00Z","attempts":1,
                      "lastAttemptAt":null,"nextAttemptAt":null,"terminalAt":null}],
             "nextRecordedAt":null,"nextStorageId":null}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body, System.Net.HttpStatusCode.OK));
        var sut = new MessagingHealthApiClient(client);

        // Act
        var delivery = await sut.ReadCatalogDelivery(
            new CatalogDeliveryFilters { WorkflowCorrelationId = Guid.Parse(Workflow) }, TestContext.Current.CancellationToken);

        // Assert
        var row = delivery.ShouldSucceed().Rows.ShouldHaveSingleItem();
        row.WorkflowCorrelationId.ShouldBe(Guid.Parse(Workflow));
    }
}
