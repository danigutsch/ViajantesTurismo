using System.Net;
using System.Text.Json.Serialization.Metadata;
using SharedKernel.HttpClients;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Sends create requests whose record has an identifier that the caller chose.</summary>
internal static class CreateRequests
{
    /// <summary>Sends the create. When the API already has the record, the outcome is a conflict with the location of that record.</summary>
    /// <param name="httpClient">The Admin API client.</param>
    /// <param name="request">The create request, sent to the collection of the record. This method disposes it.</param>
    /// <param name="id">The identifier that the caller chose.</param>
    /// <param name="validationProblemJson">The JSON metadata of a validation problem.</param>
    /// <param name="ct">Cancels the request.</param>
    public static async Task<HttpOutcome> Send(
        HttpClient httpClient,
        HttpRequestMessage request,
        Guid id,
        JsonTypeInfo<ContractValidationProblemDto> validationProblemJson,
        CancellationToken ct)
    {
        var existing = new Uri($"{request.RequestUri}/{id}", UriKind.Relative);
        var outcome = await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.Created, validationProblemJson, ct).ConfigureAwait(false);
        return outcome.ProblemCode == ApiProblemCodes.AlreadyCreated ? outcome with
        {
            Location = existing
        } : outcome;
    }
}
