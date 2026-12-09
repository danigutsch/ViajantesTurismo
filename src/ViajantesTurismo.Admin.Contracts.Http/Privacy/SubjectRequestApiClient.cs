using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Sends data-subject request case actions to the Admin API.</summary>
/// <param name="httpClient">The configured Admin API client.</param>
public sealed class SubjectRequestApiClient(HttpClient httpClient) : ISubjectRequestApiClient
{
    private const string Route = "/api/v1/privacy/subject-requests";

    /// <inheritdoc />
    public async Task<HttpOutcome<GetSubjectRequestsDto>> List(CancellationToken ct)
    {
        var json = SubjectRequestApiClientJsonContext.Default;
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri(Route, UriKind.Relative)),
            HttpStatusCode.OK,
            json.GetSubjectRequestsDto,
            json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Open(CreateSubjectRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = SubjectRequestApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri(Route, UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.CreateSubjectRequestDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.Created, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> VerifyIdentity(Guid caseId, VerifySubjectIdentityDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = SubjectRequestApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, CaseUri(caseId, "/identity-verification"))
        {
            Content = JsonContent.Create(request, json.VerifySubjectIdentityDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Reject(Guid caseId, RejectSubjectRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = SubjectRequestApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, CaseUri(caseId, "/rejection"))
        {
            Content = JsonContent.Create(request, json.RejectSubjectRequestDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetSubjectAccessExportDto>> DeliverExport(Guid caseId, CancellationToken ct)
    {
        var json = SubjectRequestApiClientJsonContext.Default;
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, CaseUri(caseId, "/access-export")),
            HttpStatusCode.OK,
            json.GetSubjectAccessExportDto,
            json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> RequestErasure(Guid caseId, CancellationToken ct) => await Post(caseId, "/erasure", ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome> ApproveErasure(Guid caseId, CancellationToken ct) => await Post(caseId, "/erasure/approval", ct).ConfigureAwait(false);

    private async Task<HttpOutcome> Post(Guid caseId, string action, CancellationToken ct) =>
        await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, CaseUri(caseId, action)),
            HttpStatusCode.NoContent,
            SubjectRequestApiClientJsonContext.Default.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

    private static Uri CaseUri(Guid caseId, string action) => new($"{Route}/{caseId:D}{action}", UriKind.Relative);
}
