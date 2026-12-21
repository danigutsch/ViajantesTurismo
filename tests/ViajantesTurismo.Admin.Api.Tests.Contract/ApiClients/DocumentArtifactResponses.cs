using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Builds the responses that the document artifact download receives.</summary>
internal static class DocumentArtifactResponses
{
    /// <summary>Builds a 200 response that carries an HTML document and, optionally, a content disposition.</summary>
    /// <param name="html">The document.</param>
    /// <param name="disposition">The content disposition, or <see langword="null" /> to send none.</param>
    /// <returns>The response.</returns>
    public static HttpResponseMessage Html(string html, ContentDispositionHeaderValue? disposition = null)
    {
        var content = new StringContent(html, Encoding.UTF8, "text/html");
        content.Headers.ContentDisposition = disposition;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Builds a 400 problem response whose body stays open for reading until the stream is released.</summary>
    /// <param name="body">The stream that the body is read from.</param>
    /// <returns>The response.</returns>
    public static HttpResponseMessage StalledProblem(Stream body) =>
        new(HttpStatusCode.BadRequest)
        {
            Content = new StreamContent(body)
            {
                Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json") }
            }
        };
}
