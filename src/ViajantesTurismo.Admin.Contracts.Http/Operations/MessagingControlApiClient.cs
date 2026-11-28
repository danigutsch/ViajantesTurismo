using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Sends confirmed messaging controls to the Admin API.</summary>
/// <param name="httpClient">The configured Admin API client.</param>
public sealed class MessagingControlApiClient(HttpClient httpClient) : IMessagingControlApiClient
{
    private const string MessagingRoute = "/api/v1/operations/messaging";

    /// <inheritdoc />
    public Task<HttpOutcome<MessagingBodyDto>> ReadOutboxBody(string eventId, CreateMessagingControlDto request, CancellationToken ct) =>
        ReadBody($"outbox/{Escape(eventId)}/body", eventId, request, ct);

    /// <inheritdoc />
    public Task<HttpOutcome<MessagingBodyDto>> ReadCatalogDeliveryBody(string eventId, CreateMessagingControlDto request, CancellationToken ct) =>
        ReadBody($"catalog-delivery/{Escape(eventId)}/body", eventId, request, ct);

    /// <inheritdoc />
    public Task<HttpOutcome> RequeueCatalogDelivery(string eventId, CreateMessagingControlDto request, CancellationToken ct)
    {
        var json = MessagingControlApiClientJsonContext.Default;
        return HttpOutcomeMapper.Send(httpClient, CreateRequest($"catalog-delivery/{Escape(eventId)}/requeue", request),
            HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct);
    }

    /// <inheritdoc />
    public Task<HttpOutcome<MessagingDiagnosticsExportDto>> ExportDiagnostics(string eventId, CreateMessagingControlDto request, CancellationToken ct)
    {
        var json = MessagingControlApiClientJsonContext.Default;
        return HttpOutcomeMapper.Send(httpClient, CreateRequest($"events/{Escape(eventId)}/export", request),
            HttpStatusCode.OK, json.MessagingDiagnosticsExportDto, json.ContractValidationProblemDto,
            validateValue: export => string.Equals(export.EventId, eventId, StringComparison.Ordinal)
                && export.CatalogDeliveries is not null
                && export.CatalogDeliveries.All(row => row is not null && string.Equals(row.EventId, eventId, StringComparison.Ordinal))
                && (export.Outbox is null || string.Equals(export.Outbox.EventId, eventId, StringComparison.Ordinal)),
            ct);
    }

    private Task<HttpOutcome<MessagingBodyDto>> ReadBody(string path, string eventId, CreateMessagingControlDto request, CancellationToken ct)
    {
        var json = MessagingControlApiClientJsonContext.Default;
        return HttpOutcomeMapper.Send(httpClient, CreateRequest(path, request),
            HttpStatusCode.OK, json.MessagingBodyDto, json.ContractValidationProblemDto,
            validateValue: body => string.Equals(body.EventId, eventId, StringComparison.Ordinal)
                && !string.IsNullOrEmpty(body.EventType)
                && !string.IsNullOrEmpty(body.PayloadEncoding)
                && body.Payload is not null,
            ct);
    }

    private static HttpRequestMessage CreateRequest(string path, CreateMessagingControlDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new HttpRequestMessage(HttpMethod.Post, new Uri($"{MessagingRoute}/{path}", UriKind.Relative))
        {
            Content = JsonContent.Create(request, MessagingControlApiClientJsonContext.Default.CreateMessagingControlDto),
        };
    }

    private static string Escape(string eventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        return Uri.EscapeDataString(eventId);
    }
}
