using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>HTTP client for the Admin generated-documents API.</summary>
public sealed class DocumentsApiClient(HttpClient httpClient) : IDocumentsApiClient
{
    private const string RoutePrefix = "/api/v1/documents";
    private static readonly DocumentsApiClientJsonContext Json = DocumentsApiClientJsonContext.Default;

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> GetDocumentById(Guid id, CancellationToken ct)
    {
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri($"{RoutePrefix}/{id}", UriKind.Relative)),
            HttpStatusCode.OK,
            Json.GetDocumentDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> GenerateContractDraft(Guid bookingId, string idempotencyKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        return await PostCommand($"{RoutePrefix}/bookings/{bookingId}/contract-drafts", HttpStatusCode.Created, idempotencyKey, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> BeginReview(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/review", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> RequestChanges(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/changes-requested", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> AcknowledgeChanges(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/changes-acknowledged", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> UpdateField(Guid documentId, string fieldId, UpdateDocumentFieldDto dto, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldId);
        ArgumentNullException.ThrowIfNull(dto);

        var request = new HttpRequestMessage(
            HttpMethod.Patch,
            new Uri($"{RoutePrefix}/{documentId}/fields/{Uri.EscapeDataString(fieldId)}", UriKind.Relative))
        {
            Content = JsonContent.Create(dto, Json.UpdateDocumentFieldDto)
        };
        return await HttpOutcomeMapper.Send(
            httpClient,
            request,
            HttpStatusCode.OK,
            Json.GetDocumentDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> Approve(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/approve", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> Finalize(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/finalize", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> Regenerate(Guid documentId, string idempotencyKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        return await PostCommand($"{RoutePrefix}/{documentId}/regenerate", HttpStatusCode.OK, idempotencyKey, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> Void(Guid documentId, CancellationToken ct) =>
        await PostCommand($"{RoutePrefix}/{documentId}/void", HttpStatusCode.OK, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<DocumentArtifactResponse?> DownloadFinalizedArtifact(Guid documentId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri($"{RoutePrefix}/{documentId}/download", UriKind.Relative));
        using var timeoutSource = httpClient.Timeout == Timeout.InfiniteTimeSpan
            ? null
            : CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutSource?.CancelAfter(httpClient.Timeout);
        var requestToken = timeoutSource?.Token ?? ct;

        try
        {
            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                requestToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            await ContractHttpValidation.EnsureSuccessOrThrowValidationException(
                response,
                Json.ContractValidationProblemDto,
                requestToken).ConfigureAwait(false);
            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, DocumentArtifactResponse.MediaType, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The document artifact response must be HTML.");
            }

            var content = await response.Content.ReadAsByteArrayAsync(requestToken).ConfigureAwait(false);
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? $"{documentId:N}.html";
            return new DocumentArtifactResponse(content, fileName);
        }
        catch (OperationCanceledException exception) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(exception.Message, exception, ct);
        }
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> PlaceHold(Guid documentId, CreateDocumentHoldDto dto, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{RoutePrefix}/{documentId}/holds", UriKind.Relative))
        {
            Content = JsonContent.Create(dto, Json.CreateDocumentHoldDto)
        };
        return await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.Created, Json.GetDocumentHoldDto, Json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<IReadOnlyList<GetDocumentHoldDto>>> ListHolds(Guid documentId, CancellationToken ct) =>
        await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri($"{RoutePrefix}/{documentId}/holds", UriKind.Relative)),
            HttpStatusCode.OK,
            Json.IReadOnlyListGetDocumentHoldDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> ReleaseHold(Guid documentId, Guid holdId, ReleaseDocumentHoldDto dto, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{RoutePrefix}/{documentId}/holds/{holdId}/release", UriKind.Relative))
        {
            Content = JsonContent.Create(dto, Json.ReleaseDocumentHoldDto)
        };
        var outcome = await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.OK, Json.GetDocumentHoldDto, Json.ContractValidationProblemDto, ct).ConfigureAwait(false);
        return ApiProblemCodes.IsAlreadyCreated(request) ? await ReadReleasedHold(documentId, holdId, ct).ConfigureAwait(false) : outcome;
    }

    private async Task<HttpOutcome<GetDocumentHoldDto>> ReadReleasedHold(Guid documentId, Guid holdId, CancellationToken ct)
    {
        var holds = await ListHolds(documentId, ct).ConfigureAwait(false);
        if (holds is not { Kind: HttpOutcomeKind.Succeeded, Value: { } current })
        {
            return new HttpOutcome<GetDocumentHoldDto>
            {
                Kind = holds.Kind,
                StatusCode = holds.StatusCode,
                Message = holds.Message
            };
        }

        // Another staff member can withdraw the release request before this read. The hold then shows no release.
        var hold = current.FirstOrDefault(candidate => candidate.Id == holdId && (candidate.ReleasedAt is not null || candidate.PendingRelease is not null));
        return hold is null
            ? HttpOutcomeMapper.Status<GetDocumentHoldDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict)
            : new HttpOutcome<GetDocumentHoldDto>
            {
                Kind = HttpOutcomeKind.Conflict,
                StatusCode = HttpStatusCode.Conflict,
                Location = new Uri($"{RoutePrefix}/{documentId}/holds/{holdId}", UriKind.Relative),
                Value = hold
            };
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> ApproveHoldRelease(Guid documentId, Guid holdId, CancellationToken ct) =>
        await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri($"{RoutePrefix}/{documentId}/holds/{holdId}/release/approve", UriKind.Relative)),
            HttpStatusCode.OK,
            Json.GetDocumentHoldDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> WithdrawHoldRelease(Guid documentId, Guid holdId, CancellationToken ct) =>
        await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri($"{RoutePrefix}/{documentId}/holds/{holdId}/release/withdraw", UriKind.Relative)),
            HttpStatusCode.OK,
            Json.GetDocumentHoldDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldOverviewPageDto>> ListHoldOverview(DocumentHoldOverviewQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri($"{RoutePrefix}/holds{query.ToQueryString()}", UriKind.Relative)),
            HttpStatusCode.OK,
            Json.GetDocumentHoldOverviewPageDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    private async Task<HttpOutcome<GetDocumentDto>> PostCommand(
        string requestUri,
        HttpStatusCode successStatusCode,
        CancellationToken ct) =>
        await PostCommand(new HttpRequestMessage(HttpMethod.Post, new Uri(requestUri, UriKind.Relative)), successStatusCode, ct).ConfigureAwait(false);

    private async Task<HttpOutcome<GetDocumentDto>> PostCommand(
        string requestUri,
        HttpStatusCode successStatusCode,
        string idempotencyKey,
        CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(requestUri, UriKind.Relative));
        request.Headers.Add(ContractConstants.IdempotencyKeyHeaderName, idempotencyKey);
        return await PostCommand(request, successStatusCode, ct).ConfigureAwait(false);
    }

    private async Task<HttpOutcome<GetDocumentDto>> PostCommand(
        HttpRequestMessage request,
        HttpStatusCode successStatusCode,
        CancellationToken ct)
    {
        return await HttpOutcomeMapper.Send(
            httpClient,
            request,
            successStatusCode,
            Json.GetDocumentDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }
}
