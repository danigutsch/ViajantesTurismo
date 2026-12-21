using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Builds the responses that the disposition history export receives.</summary>
internal static class DispositionHistoryResponses
{
    /// <summary>Builds a 200 response that carries a JSON export and, optionally, a content disposition.</summary>
    /// <param name="json">The export.</param>
    /// <param name="disposition">The content disposition, or <see langword="null" /> to send none.</param>
    /// <returns>The response.</returns>
    public static HttpResponseMessage Export(string json, ContentDispositionHeaderValue? disposition = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        response.Content.Headers.ContentDisposition = disposition;
        return response;
    }
}
