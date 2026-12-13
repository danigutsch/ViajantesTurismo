using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class MessagingHealthApiClientTests
{
    [Fact]
    public async Task Messaging_health_is_read_with_its_aggregate_counts_and_absent_optional_values()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse("""
                {"observedAtUtc":"2026-12-09T09:00:00Z","catalogTerminalDeliveryFailureCount":2,
                 "catalogOldestTerminalFailureAt":"2026-12-08T09:00:00Z","catalogRetryCount":5,
                 "catalogOldestRetryReceivedAt":null,"catalogDueRetryCount":1}
                """);
        });
        var sut = new MessagingHealthApiClient(httpClient);

        // Act
        var outcome = await sut.ReadMessagingHealth(TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("GET /api/v1/operations/messaging");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var health = outcome.Value.ShouldNotBeNull();
        health.ObservedAtUtc.ShouldBe(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        health.AdminPendingOutboxCount.ShouldBeNull();
        health.CatalogTerminalDeliveryFailureCount.ShouldBe(2);
        health.CatalogRetryCount.ShouldBe(5);
        health.CatalogOldestRetryReceivedAt.ShouldBeNull();
        health.CatalogDueRetryCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized, HttpOutcomeKind.Unauthorized)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpOutcomeKind.UnexpectedStatus)]
    public async Task Messaging_health_reports_a_refusal_with_its_status(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new MessagingHealthApiClient(httpClient);

        // Act
        var outcome = await sut.ReadMessagingHealth(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }
}
