using System.Net;
using System.Text.Json;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[TestScope(TestScope.Component)]
public sealed class MessagingControlApiClientTests
{
    private const string EventId = "event 1/+";
    private const string EscapedEventId = "event%201%2F%2B";

    private static readonly CreateMessagingControlDto Request = new()
    {
        RequestId = Guid.Parse("0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091"),
        Confirmed = true,
        Reason = "Investigating a stuck delivery.",
    };

    [Fact]
    public async Task Each_control_posts_the_confirmed_request_to_its_escaped_event_route()
    {
        // Arrange
        List<(HttpMethod Method, string? Path, string Body)> sent = [];
        const string body = $$"""{"eventId":"{{EventId}}","eventType":"Tours.Created+V1","dataContentType":"application/json","payloadEncoding":"Json","payload":"{}"}""";
        const string export = $$"""{"eventId":"{{EventId}}","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":[]}""";
        using var client = ContractHttpClientTestHelper.CreateClient(async (message, ct) =>
        {
            var content = await message.Content!.ReadAsStringAsync(ct);
            var path = message.RequestUri?.GetComponents(UriComponents.Path | UriComponents.KeepDelimiter, UriFormat.UriEscaped);
            sent.Add((message.Method, path, content));
            return path switch
            {
                not null when path.EndsWith("/requeue", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.NoContent),
                not null when path.EndsWith("/export", StringComparison.Ordinal) => ContractHttpClientTestHelper.JsonResponse(export, HttpStatusCode.OK),
                _ => ContractHttpClientTestHelper.JsonResponse(body, HttpStatusCode.OK),
            };
        });
        var sut = new MessagingControlApiClient(client);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outboxBody = await sut.ReadOutboxBody(EventId, Request, ct);
        var deliveryBody = await sut.ReadCatalogDeliveryBody(EventId, Request, ct);
        var requeue = await sut.RequeueCatalogDelivery(EventId, Request, ct);
        var exported = await sut.ExportDiagnostics(EventId, Request, ct);

        // Assert
        new[] { outboxBody.Kind, deliveryBody.Kind, requeue.Kind, exported.Kind }.ShouldAllSatisfy(kind => kind.ShouldBe(HttpOutcomeKind.Succeeded));
        sent.Select(static request => request.Path).ShouldBe([
            $"/api/v1/operations/messaging/outbox/{EscapedEventId}/body",
            $"/api/v1/operations/messaging/catalog-delivery/{EscapedEventId}/body",
            $"/api/v1/operations/messaging/catalog-delivery/{EscapedEventId}/requeue",
            $"/api/v1/operations/messaging/events/{EscapedEventId}/export",
        ]);
        sent.ShouldAllSatisfy(request => request.Method.ShouldBe(HttpMethod.Post));
        var payload = JsonElement.Parse(sent[0].Body);
        var requestId = payload.GetProperty("requestId").GetGuid();
        requestId.ShouldBe(Request.RequestId);
        var confirmed = payload.GetProperty("confirmed").GetBoolean();
        confirmed.ShouldBeTrue();
        var body0 = outboxBody.Value.ShouldNotBeNull();
        body0.Payload.ShouldBe("{}");
        exported.Value.ShouldNotBeNull().CatalogDeliveries.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{"eventId":"another-event","eventType":"T","dataContentType":null,"payloadEncoding":"Json","payload":"{}"}""")]
    [InlineData("""{"eventId":"event 1/+","eventType":"T","dataContentType":null,"payloadEncoding":"Json","payload":null}""")]
    [InlineData("""{"eventId":"event 1/+","eventType":"","dataContentType":null,"payloadEncoding":"Json","payload":"{}"}""")]
    public async Task A_body_for_another_event_or_without_a_payload_is_malformed(string body)
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body, HttpStatusCode.OK));
        var sut = new MessagingControlApiClient(client);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outbox = await sut.ReadOutboxBody(EventId, Request, ct);
        var delivery = await sut.ReadCatalogDeliveryBody(EventId, Request, ct);

        // Assert
        new[] { outbox.Kind, delivery.Kind }.ShouldBe([HttpOutcomeKind.MalformedBody, HttpOutcomeKind.MalformedBody]);
        outbox.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("""{"eventId":"another-event","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":[]}""")]
    [InlineData("""{"eventId":"event 1/+","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":null}""")]
    [InlineData("""{"eventId":"event 1/+","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":[{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"another-event","eventType":"T","recordedAt":"2026-11-25T10:30:00Z","attempts":1,"lastAttemptAt":null,"nextAttemptAt":null,"terminalAt":null}]}""")]
    [InlineData("""{"eventId":"event 1/+","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":[null]}""")]
    [InlineData("""{"eventId":"event 1/+","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"another-event","eventType":"T","recordedAt":"2026-11-25T10:30:00Z","attempts":0,"lastAttemptAt":null,"nextAttemptAt":null},"catalogDeliveries":[]}""")]
    public async Task An_export_for_another_event_is_malformed(string body)
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body, HttpStatusCode.OK));
        var sut = new MessagingControlApiClient(client);

        // Act
        var outcome = await sut.ExportDiagnostics(EventId, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests, HttpOutcomeKind.UnexpectedStatus)]
    public async Task Requeue_reports_documented_rejections(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new MessagingControlApiClient(client);

        // Act
        var outcome = await sut.RequeueCatalogDelivery(EventId, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
    }

    [Fact]
    public async Task An_export_with_the_outbox_row_and_deliveries_of_the_event_is_accepted()
    {
        // Arrange
        const string export = $$"""
            {"eventId":"{{EventId}}","exportedAtUtc":"2026-11-25T10:30:00Z",
             "outbox":{"storageId":"11111111-1111-1111-1111-111111111111","eventId":"{{EventId}}","eventType":"T","recordedAt":"2026-11-25T10:30:00Z","attempts":0,"lastAttemptAt":null,"nextAttemptAt":null},
             "catalogDeliveries":[{"storageId":"22222222-2222-2222-2222-222222222222","eventId":"{{EventId}}","eventType":"T","recordedAt":"2026-11-25T10:30:00Z","attempts":1,"lastAttemptAt":null,"nextAttemptAt":null,"terminalAt":null}]}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(export, HttpStatusCode.OK));
        var sut = new MessagingControlApiClient(client);

        // Act
        var outcome = await sut.ExportDiagnostics(EventId, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var exported = outcome.Value.ShouldNotBeNull();
        exported.Outbox.ShouldNotBeNull().EventId.ShouldBe(EventId);
        exported.CatalogDeliveries.ShouldHaveSingleItem().EventId.ShouldBe(EventId);
    }

    [Fact]
    public async Task An_export_of_an_event_without_an_outbox_row_or_deliveries_is_accepted()
    {
        // Arrange
        const string export = $$"""{"eventId":"{{EventId}}","exportedAtUtc":"2026-11-25T10:30:00Z","outbox":null,"catalogDeliveries":[]}""";
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(export, HttpStatusCode.OK));
        var sut = new MessagingControlApiClient(client);

        // Act
        var outcome = await sut.ExportDiagnostics(EventId, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var exported = outcome.Value.ShouldNotBeNull();
        exported.EventId.ShouldBe(EventId);
        exported.Outbox.ShouldBeNull();
        exported.CatalogDeliveries.ShouldBeEmpty();
    }
}
