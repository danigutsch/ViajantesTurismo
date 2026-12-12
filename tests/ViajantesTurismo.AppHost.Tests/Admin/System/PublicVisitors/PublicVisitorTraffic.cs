using System.Globalization;
using System.Net;
using System.Security.Cryptography;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PublicVisitors;

/// <summary>
/// Sends rate-limited Public Web media requests to one replica as distinct visitors, standing in for the ingress in front of it.
/// The caller owns the client.
/// </summary>
/// <remarks>
/// Every replica sees the test as a loopback peer, which Public Web trusts as a proxy by default with a forwarding depth of one;
/// the test therefore appends the visitor address and the original HTTPS scheme the way a TLS-terminating ingress would. The
/// media identifiers are new, so admitted requests end in 404 from Catalog.
/// </remarks>
internal sealed class PublicVisitorTraffic(HttpClient client)
{
    /// <summary>Returns a new address in a benchmarking network, so visitors of different networks never collide.</summary>
    /// <param name="network">0 or 1: selects 198.18.0.0/16 or 198.19.0.0/16.</param>
    public static string NewVisitor(int network)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(network);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(network, 1);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"198.{18 + network}.{RandomNumberGenerator.GetInt32(256)}.{RandomNumberGenerator.GetInt32(1, 255)}");
    }

    /// <summary>Sends one request with the given forwarded-for chain and returns its status code.</summary>
    public async Task<HttpStatusCode> Status(string forwardedFor, CancellationToken ct)
    {
        using var response = await Send(forwardedFor, ct);
        return response.StatusCode;
    }

    /// <summary>Sends one request with the given forwarded-for chain; the caller disposes the response.</summary>
    public async Task<HttpResponseMessage> Send(string forwardedFor, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(forwardedFor);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        return await client.SendAsync(request, ct);
    }
}
