using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Sends staff directory requests to the Admin API.</summary>
/// <param name="httpClient">The configured Admin API client.</param>
public sealed class StaffDirectoryApiClient(HttpClient httpClient) : IStaffDirectoryApiClient
{
    private const string StaffRoute = "/api/v1/staff";

    /// <inheritdoc />
    public async Task<HttpOutcome> EnsureInitialMember(CancellationToken ct) =>
        await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri(StaffRoute + "/initial-member", UriKind.Relative)),
            HttpStatusCode.NoContent,
            StaffDirectoryApiClientJsonContext.Default.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetStaffDirectoryDto>> Read(CancellationToken ct)
    {
        var json = StaffDirectoryApiClientJsonContext.Default;
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri(StaffRoute, UriKind.Relative)),
            HttpStatusCode.OK,
            json.GetStaffDirectoryDto,
            json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Register(CreateStaffMemberDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = StaffDirectoryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri(StaffRoute, UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.CreateStaffMemberDto),
        };
        return await CreateRequests.Send(httpClient, message, request.Id, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> ChangeRole(Guid memberId, ChangeStaffMemberRoleDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = StaffDirectoryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{StaffRoute}/{memberId}/role", UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.ChangeStaffMemberRoleDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Deactivate(Guid memberId, DeactivateStaffMemberDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = StaffDirectoryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{StaffRoute}/{memberId}/deactivate", UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.DeactivateStaffMemberDto),
        };
        return await HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.NoContent, json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }
}
