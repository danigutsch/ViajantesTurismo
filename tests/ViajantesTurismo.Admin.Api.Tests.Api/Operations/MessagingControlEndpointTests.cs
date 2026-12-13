using System.Text.Json;
using SharedKernel.HttpClients;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class MessagingControlEndpointTests
{
    private const string Messaging = "/api/v1/operations/messaging";
    private const string EventId = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    public static TheoryData<string> ControlRoutes =>
    [
        $"{Messaging}/outbox/{EventId}/body",
        $"{Messaging}/catalog-delivery/{EventId}/body",
        $"{Messaging}/catalog-delivery/{EventId}/requeue",
        $"{Messaging}/events/{EventId}/export",
    ];

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("OperationsScheduleController", HttpStatusCode.Forbidden)]
    public async Task Only_an_admin_can_reach_any_messaging_control(string? role, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        if (role is not null)
        {
            AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        // Act
        List<HttpStatusCode> statuses = [];
        foreach (var route in ControlRoutes)
        {
            using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), MessagingOperationsFixtures.Confirmed(), ct);
            statuses.Add(response.StatusCode);
        }

        // Assert
        statuses.ShouldAllSatisfy(status => status.ShouldBe(expected));
        store.Received.ShouldBeNull();
    }

    [Fact]
    public async Task A_sole_admin_loads_an_outbox_body_on_demand_with_no_store()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var body = new MessagingBodyDto
        {
            EventId = EventId,
            EventType = "Tours.Created+V1",
            DataContentType = "application/json",
            PayloadEncoding = "Json",
            Payload = """{"tourId":"synthetic"}""",
        };
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.WithBody(body)));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var input = MessagingOperationsFixtures.Confirmed() with
        {
            Reason = $"  {MessagingOperationsFixtures.Reason} "
        };

        // Act
        using var response = await client.PostAsJsonAsync(new Uri($"{Messaging}/outbox/{EventId}/body", UriKind.Relative), input, ct);
        var returned = await response.Content.ReadFromJsonAsync<MessagingBodyDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        returned.ShouldBe(body);
        var received = store.Received.ShouldNotBeNull();
        received.Action.ShouldBe(MessagingControlAction.ReadOutboxBody);
        received.EventId.ShouldBe(EventId);
        received.ActorId.ShouldBe("test-user");
        received.Input.ShouldBe(input);
        store.Reason.ShouldBe(MessagingOperationsFixtures.Reason);
    }

    [Theory]
    [InlineData("catalog-delivery/{0}/body", MessagingControlAction.ReadCatalogDeliveryBody, HttpStatusCode.OK)]
    [InlineData("catalog-delivery/{0}/requeue", MessagingControlAction.RequeueCatalogDelivery, HttpStatusCode.NoContent)]
    [InlineData("events/{0}/export", MessagingControlAction.ExportDiagnostics, HttpStatusCode.OK)]
    public async Task Each_route_dispatches_its_own_confirmed_action(string path, MessagingControlAction expected, HttpStatusCode status)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var result = expected switch
        {
            MessagingControlAction.ReadCatalogDeliveryBody => MessagingControlResult.WithBody(new MessagingBodyDto
            {
                EventId = EventId,
                EventType = "Tours.Created+V1",
                DataContentType = null,
                PayloadEncoding = "Json",
                Payload = "{}",
            }),
            MessagingControlAction.ExportDiagnostics => MessagingControlResult.WithExport(new MessagingDiagnosticsExportDto
            {
                EventId = EventId,
                ExportedAtUtc = DateTimeOffset.UnixEpoch,
                Outbox = null,
                CatalogDeliveries = [],
            }),
            _ => MessagingControlResult.Completed,
        };
        var store = new RecordingMessagingControlStore(Result.Ok(result));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var route = string.Format(System.Globalization.CultureInfo.InvariantCulture, path, EventId);

        // Act
        using var response = await client.PostAsJsonAsync(new Uri($"{Messaging}/{route}", UriKind.Relative), MessagingOperationsFixtures.Confirmed(), ct);

        // Assert
        response.StatusCode.ShouldBe(status);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var received = store.Received.ShouldNotBeNull();
        received.Action.ShouldBe(expected);
    }

    [Fact]
    public async Task Export_contains_only_delivery_metadata()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var export = new MessagingDiagnosticsExportDto
        {
            EventId = EventId,
            ExportedAtUtc = DateTimeOffset.UnixEpoch.AddHours(2),
            Outbox = new OutboxDeliveryRowDto
            {
                StorageId = Guid.CreateVersion7(),
                EventId = EventId,
                EventType = "Tours.Created+V1",
                RecordedAt = DateTimeOffset.UnixEpoch,
                Attempts = 0,
                LastAttemptAt = null,
                NextAttemptAt = null,
                PublishedAt = DateTimeOffset.UnixEpoch.AddMinutes(1),
            },
            CatalogDeliveries = [],
        };
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.WithExport(export)));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.PostAsJsonAsync(new Uri($"{Messaging}/events/{EventId}/export", UriKind.Relative), MessagingOperationsFixtures.Confirmed(), ct);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var fields = document.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        fields.ShouldBe(["catalogDeliveries", "eventId", "exportedAtUtc", "outbox"]);
        var text = document.GetRawText();
        text.ShouldNotContain("payload", StringComparison.OrdinalIgnoreCase);
        text.ShouldNotContain("error", StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false, MessagingOperationsFixtures.Reason, true)]
    [InlineData(true, "", true)]
    [InlineData(true, "   ", true)]
    [InlineData(true, MessagingOperationsFixtures.Reason, false)]
    public async Task Unconfirmed_unexplained_or_unidentified_controls_never_reach_the_store(bool confirmed, string reason, bool hasRequestId)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var input = new CreateMessagingControlDto
        {
            RequestId = hasRequestId ? Guid.CreateVersion7() : Guid.Empty,
            Confirmed = confirmed,
            Reason = reason,
        };

        // Act
        using var response = await client.PostAsJsonAsync(
            new Uri($"{Messaging}/catalog-delivery/{EventId}/requeue", UriKind.Relative), input, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Received.ShouldBeNull();
    }

    [Fact]
    public async Task An_overlong_reason_or_event_identifier_never_reaches_the_store()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var longReason = MessagingOperationsFixtures.Confirmed() with
        {
            Reason = new string('r', ContractConstants.MaxMessagingControlReasonLength + 1)
        };
        var longEventId = new string('e', ContractConstants.MaxMessagingEventIdLength + 1);

        // Act
        using var reasonResponse = await client.PostAsJsonAsync(
            new Uri($"{Messaging}/catalog-delivery/{EventId}/requeue", UriKind.Relative), longReason, ct);
        using var eventResponse = await client.PostAsJsonAsync(
            new Uri($"{Messaging}/catalog-delivery/{longEventId}/requeue", UriKind.Relative), MessagingOperationsFixtures.Confirmed(), ct);

        // Assert
        reasonResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        eventResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        store.Received.ShouldBeNull();
    }

    [Theory]
    [InlineData(ResultStatus.NotFound, HttpStatusCode.NotFound)]
    [InlineData(ResultStatus.Conflict, HttpStatusCode.Conflict)]
    public async Task Store_rejections_map_to_typed_problem_statuses(ResultStatus status, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var failure = status == ResultStatus.NotFound
            ? Result.NotFound(detail: "No terminal Catalog delivery matches this event.").ConvertError<MessagingControlResult>()
            : Result.Conflict(detail: "The delivery is not a terminal failure.").ConvertError<MessagingControlResult>();
        var store = new RecordingMessagingControlStore(failure);
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        List<(HttpStatusCode Status, bool NoStore)> responses = [];
        foreach (var route in ControlRoutes)
        {
            using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), MessagingOperationsFixtures.Confirmed(), ct);
            responses.Add((response.StatusCode, response.Headers.CacheControl?.NoStore == true));
        }

        // Assert
        responses.ShouldAllSatisfy(response => response.ShouldBe((expected, true)));
    }

    [Fact]
    public async Task Every_route_returns_a_validation_problem_for_an_unconfirmed_control()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var unconfirmed = MessagingOperationsFixtures.Confirmed() with
        {
            Confirmed = false
        };

        // Act
        List<HttpStatusCode> statuses = [];
        foreach (var route in ControlRoutes)
        {
            using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), unconfirmed, ct);
            statuses.Add(response.StatusCode);
        }

        // Assert
        statuses.ShouldAllSatisfy(status => status.ShouldBe(HttpStatusCode.BadRequest));
        store.Received.ShouldBeNull();
    }

    [Fact]
    public async Task The_typed_client_requeues_and_exports_for_a_sole_admin()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var export = new MessagingDiagnosticsExportDto
        {
            EventId = EventId,
            ExportedAtUtc = DateTimeOffset.UnixEpoch,
            Outbox = null,
            CatalogDeliveries = [],
        };
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.WithExport(export)));
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IMessagingControlStore>(store));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var controls = new MessagingControlApiClient(client);
        var input = MessagingOperationsFixtures.Confirmed();

        // Act
        var exported = await controls.ExportDiagnostics(EventId, input, ct);
        var exportAction = store.Received?.Action;
        var requeued = await controls.RequeueCatalogDelivery(EventId, input, ct);
        var requeueAction = store.Received?.Action;

        // Assert
        exported.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var exportedValue = exported.Value.ShouldNotBeNull();
        exportedValue.EventId.ShouldBe(EventId);
        exportedValue.CatalogDeliveries.ShouldBeEmpty();
        exportAction.ShouldBe(MessagingControlAction.ExportDiagnostics);
        requeued.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        requeueAction.ShouldBe(MessagingControlAction.RequeueCatalogDelivery);
    }
}
