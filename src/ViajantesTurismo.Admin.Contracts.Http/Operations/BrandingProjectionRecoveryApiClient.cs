using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Reads and runs the audited Admin Branding projection recovery.</summary>
/// <param name="httpClient">The configured Admin API client.</param>
public sealed class BrandingProjectionRecoveryApiClient(HttpClient httpClient) : IBrandingProjectionRecoveryApiClient
{
    private const string RecoveryRoute = "/api/v1/operations/branding-recovery";

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBrandingProjectionRecoveryDto>> Read(CancellationToken ct)
    {
        var json = BrandingProjectionRecoveryApiClientJsonContext.Default;
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri(RecoveryRoute, UriKind.Relative)),
            HttpStatusCode.OK,
            json.GetBrandingProjectionRecoveryDto,
            json.ContractValidationProblemDto,
            validateValue: IsConsistent,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Begin(CreateBrandingProjectionRecoveryDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var json = BrandingProjectionRecoveryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{RecoveryRoute}/begin", UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.CreateBrandingProjectionRecoveryDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> AuthorizeReseed(CreateBrandingReseedAuthorizationDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var json = BrandingProjectionRecoveryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{RecoveryRoute}/reseed-authorization", UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.CreateBrandingReseedAuthorizationDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    private static bool IsConsistent(GetBrandingProjectionRecoveryDto status) =>
        status.SourceEpoch.HasValue == status.SourceRevision.HasValue
        && (status.IsRecovering || (status.RecoveringSince is null && status.AuthorizedReseed is null));
}
