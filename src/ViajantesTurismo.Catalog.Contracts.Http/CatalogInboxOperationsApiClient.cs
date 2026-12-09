using System.Globalization;
using System.Net;
using System.Text.Json;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Reads the Admin-only inbox evidence from the Catalog API.</summary>
public sealed class CatalogInboxOperationsApiClient(HttpClient httpClient) : ICatalogInboxOperationsApiClient
{
    private const string InboxRoute = "/api/v1/catalog/operations/messaging/inbox";

    private static readonly CatalogToursApiClientJsonContext InboxJson = new(
        new JsonSerializerOptions(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true });

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogInboxHealthDto>> ReadHealth(CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(InboxRoute, UriKind.Relative));
        return await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.OK, InboxJson.GetCatalogInboxHealthDto,
            CatalogToursApiClientJsonContext.Default.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogInboxDuplicatePageDto>> ReadPage(CatalogInboxDuplicateFilters filters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filters);

        var path = $"{InboxRoute}/duplicates?limit={filters.Limit.ToString(CultureInfo.InvariantCulture)}";
        if (filters.EventId is { } eventId)
        {
            path += $"&eventId={eventId:D}";
        }

        if (filters.ObservedSince is { } since)
        {
            var observedSince = Uri.EscapeDataString(since.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            path += $"&observedSince={observedSince}";
        }

        if (filters.AfterObservedAt is { } afterObservedAt)
        {
            var observedAt = Uri.EscapeDataString(afterObservedAt.ToString("O", CultureInfo.InvariantCulture));
            path += $"&afterObservedAt={observedAt}";
        }

        if (filters.AfterEventId is { } afterEventId)
        {
            path += $"&afterEventId={afterEventId:D}";
        }

        var submittedCursor = (filters.AfterObservedAt, filters.AfterEventId);
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        return await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.OK, InboxJson.GetCatalogInboxDuplicatePageDto,
            CatalogToursApiClientJsonContext.Default.ContractValidationProblemDto,
            validateValue: page => page.Rows is { } rows
                && rows.Count <= filters.Limit
                && rows.All(row => row is not null
                    && (filters.EventId is not { } requestedEventId || row.EventId == requestedEventId)
                    && (filters.ObservedSince is not { } sinceBound || row.LastObservedAt >= sinceBound)
                    && (submittedCursor is not ({ } observedAt, { } eventIdBound)
                        || (row.LastObservedAt, row.EventId).CompareTo((observedAt, eventIdBound)) < 0))
                && page.NextObservedAt.HasValue == page.NextEventId.HasValue
                && page.NextEventId != Guid.Empty
                && (page.NextObservedAt is null || (rows is [.., var last]
                    && (last.LastObservedAt, last.EventId) == (page.NextObservedAt, page.NextEventId))),
            ct).ConfigureAwait(false);
    }
}
