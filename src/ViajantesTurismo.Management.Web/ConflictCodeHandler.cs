using System.Net;
using System.Text.Json;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Web;

/// <summary>Keeps the problem code of a 409 answer on its request, so an API client can tell a repeated create from any other conflict.</summary>
internal sealed class ConflictCodeHandler : DelegatingHandler
{
    private const int MaxProblemBytes = 64 * 1024;

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Conflict)
        {
            return response;
        }

        try
        {
            await response.Content.LoadIntoBufferAsync(MaxProblemBytes, cancellationToken);
            if (await ReadCode(response.Content, cancellationToken) is { } code)
            {
                request.Options.Set(ApiProblemCodes.ConflictCode, code);
            }
        }
        catch
        {
            response.Dispose();
            throw;
        }

        return response;
    }

    private static async Task<string?> ReadCode(HttpContent content, CancellationToken ct)
    {
        try
        {
            using var problem = JsonDocument.Parse(await content.ReadAsByteArrayAsync(ct));
            return problem.RootElement.ValueKind == JsonValueKind.Object
                && problem.RootElement.TryGetProperty(ApiProblemCodes.ExtensionName, out var code)
                && code.ValueKind == JsonValueKind.String
                    ? code.GetString()
                    : null;
        }
        catch (JsonException)
        {
            // Another server on the way can answer 409 without a problem body. The status alone is then the conflict.
            return null;
        }
    }
}
