using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>What the catalog delivery page and the outbox delivery page each reported for the same response.</summary>
/// <param name="Transport">The outcome of reading the catalog delivery page.</param>
/// <param name="Outbox">The outcome of reading the outbox delivery page.</param>
internal sealed record DeliveryPageOutcomes(
    HttpOutcome<GetCatalogDeliveryPageDto> Transport,
    HttpOutcome<GetOutboxDeliveryPageDto> Outbox)
{
    /// <summary>Reads the catalog delivery page and then the outbox delivery page.</summary>
    /// <param name="sut">The client to read with.</param>
    /// <param name="transportFilters">The filters of the catalog delivery page.</param>
    /// <param name="outboxFilters">The filters of the outbox delivery page.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Both outcomes.</returns>
    public static async Task<DeliveryPageOutcomes> Read(
        MessagingHealthApiClient sut, CatalogDeliveryFilters transportFilters, OutboxDeliveryFilters outboxFilters, CancellationToken ct)
    {
        var transport = await sut.ReadCatalogDelivery(transportFilters, ct);
        var outbox = await sut.ReadOutboxDelivery(outboxFilters, ct);
        return new DeliveryPageOutcomes(transport, outbox);
    }
}
