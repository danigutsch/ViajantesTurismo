using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Is the release that the release-hold dialog requests. No endpoint updates its reason.</summary>
internal sealed class HoldReleaseRecord(IDocumentsApiClient documents, Guid documentId, Guid holdId) : ICreatedRecord<ReleaseDocumentHoldDto>
{
    /// <summary>Gets the hold that the last answer returned, or null when the request failed.</summary>
    public GetDocumentHoldDto? Hold
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Create(ReleaseDocumentHoldDto request, CancellationToken ct)
    {
        var outcome = await documents.ReleaseHold(documentId, holdId, request, ct);
        Hold = outcome.Value;
        return new HttpOutcome
        {
            Kind = outcome.Kind,
            StatusCode = outcome.StatusCode,
            Location = outcome.Location
        };
    }

    /// <inheritdoc />
    public Task<HttpOutcome<ReleaseDocumentHoldDto>> ReadStored(ReleaseDocumentHoldDto request, CancellationToken ct)
    {
        // The answer to a repeated release contains the hold as it is now, so there is nothing more to read.
        var stored = new ReleaseDocumentHoldDto
        {
            Id = request.Id,
            ReasonCode = Hold?.ReleaseReasonCode ?? Hold?.PendingRelease?.ReasonCode ?? string.Empty
        };
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, stored));
    }

    /// <inheritdoc />
    public bool AreSame(ReleaseDocumentHoldDto first, ReleaseDocumentHoldDto second) => first == second;
}
