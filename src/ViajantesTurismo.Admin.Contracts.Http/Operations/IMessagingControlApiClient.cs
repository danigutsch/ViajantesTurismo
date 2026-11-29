using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Submits confirmed and audited messaging controls through the authenticated Admin API.</summary>
public interface IMessagingControlApiClient
{
    /// <summary>Loads the stored body of one Admin outbox message.</summary>
    /// <param name="eventId">The exact stored event identifier.</param>
    /// <param name="request">The confirmation, stable request identifier and private reason.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The body for the requested event, or the Admin API outcome.</returns>
    Task<HttpOutcome<MessagingBodyDto>> ReadOutboxBody(string eventId, CreateMessagingControlDto request, CancellationToken ct);

    /// <summary>Loads the stored body of one unfinished Admin-to-Catalog delivery.</summary>
    /// <param name="eventId">The exact stored event identifier.</param>
    /// <param name="request">The confirmation, stable request identifier and private reason.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The body for the requested event, or the Admin API outcome.</returns>
    Task<HttpOutcome<MessagingBodyDto>> ReadCatalogDeliveryBody(string eventId, CreateMessagingControlDto request, CancellationToken ct);

    /// <summary>Returns one terminal Admin-to-Catalog delivery to ordinary delivery.</summary>
    /// <param name="eventId">The exact stored event identifier.</param>
    /// <param name="request">The confirmation, stable request identifier and private reason.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> RequeueCatalogDelivery(string eventId, CreateMessagingControlDto request, CancellationToken ct);

    /// <summary>Assembles the metadata-only diagnostics export for one event.</summary>
    /// <param name="eventId">The exact stored event identifier.</param>
    /// <param name="request">The confirmation, stable request identifier and private reason.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The export for the requested event, or the Admin API outcome.</returns>
    Task<HttpOutcome<MessagingDiagnosticsExportDto>> ExportDiagnostics(string eventId, CreateMessagingControlDto request, CancellationToken ct);
}
