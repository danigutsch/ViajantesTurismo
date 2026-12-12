using System.Net;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web;

namespace ViajantesTurismo.Management.WebTests.Infrastructure;

/// <summary>Sends requests through the conflict-code handler to a fixed answer.</summary>
internal static class ConflictCodeInvoker
{
    /// <summary>Creates an invoker whose server gives every request the same JSON answer.</summary>
    public static HttpMessageInvoker Create(HttpStatusCode status, string body) =>
        new(new ConflictCodeHandler
        {
            InnerHandler = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(body, status))
        });
}
