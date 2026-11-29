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
    public Task<HttpOutcome> EnsureInitialMember(CancellationToken ct) =>
        HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri(StaffRoute + "/initial-member", UriKind.Relative)),
            HttpStatusCode.NoContent,
            StaffDirectoryApiClientJsonContext.Default.ContractValidationProblemDto,
            ct);

    /// <inheritdoc />
    public Task<HttpOutcome<GetStaffDirectoryDto>> Read(CancellationToken ct)
    {
        var json = StaffDirectoryApiClientJsonContext.Default;
        return HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri(StaffRoute, UriKind.Relative)),
            HttpStatusCode.OK,
            json.GetStaffDirectoryDto,
            json.ContractValidationProblemDto,
            ct);
    }

    /// <inheritdoc />
    public Task<HttpOutcome> Register(CreateStaffMemberDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var json = StaffDirectoryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri(StaffRoute, UriKind.Relative))
        {
            Content = JsonContent.Create(request, json.CreateStaffMemberDto),
        };
        return HttpOutcomeMapper.Send(httpClient, message, HttpStatusCode.Created, json.ContractValidationProblemDto, ct);
    }

    /// <inheritdoc />
    public Task<HttpOutcome> Deactivate(Guid memberId, CancellationToken ct) =>
        HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri($"{StaffRoute}/{memberId}/deactivate", UriKind.Relative)),
            HttpStatusCode.NoContent,
            StaffDirectoryApiClientJsonContext.Default.ContractValidationProblemDto,
            ct);
}
