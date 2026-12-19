using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the hold of the place-hold form. No endpoint updates a hold.</summary>
internal sealed class HoldRecord(IDocumentsApiClient documents, Guid documentId) : ICreatedRecord<CreateDocumentHoldDto>
{
    /// <summary>Gets the hold that the last answer returned, or null when the request failed.</summary>
    public GetDocumentHoldDto? Hold
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateDocumentHoldDto request, CancellationToken ct)
    {
        var outcome = await documents.PlaceHold(documentId, request, ct);
        Hold = outcome.Value;
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CreateDocumentHoldDto>> ReadStored(CreateDocumentHoldDto request, CancellationToken ct) =>
        // WHY: The answer to a repeated placement contains the existing hold, so there is nothing more to read.
        Task.FromResult(Hold is { } hold
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, ToRequest(hold))
            : HttpOutcomeMapper.Status<CreateDocumentHoldDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));

    /// <inheritdoc />
    public bool AreSame(CreateDocumentHoldDto first, CreateDocumentHoldDto second) => first == second;

    private static CreateDocumentHoldDto ToRequest(GetDocumentHoldDto stored) => new()
    {
        Id = stored.Id,
        Basis = stored.Basis,
        PurposeCode = stored.PurposeCode,
        AuthorityReference = stored.AuthorityReference,
        ReviewDueAt = stored.ReviewDueAt,
        ExpiresAt = stored.ExpiresAt
    };
}
