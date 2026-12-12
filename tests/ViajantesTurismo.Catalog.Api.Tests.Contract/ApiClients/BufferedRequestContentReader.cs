namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Reads request content the way a buffering transport does: through the content's read stream, one span at a time.</summary>
internal static class BufferedRequestContentReader
{
    /// <summary>Reads the whole request body with synchronous span reads and returns it as UTF-8 text.</summary>
    /// <param name="request">The request whose content is read.</param>
    /// <param name="ct">The token that cancels opening the content stream.</param>
    /// <returns>The request body.</returns>
    public static string ReadBody(HttpRequestMessage request, CancellationToken ct)
    {
        using var source = request.Content.ShouldNotBeNull().ReadAsStream(ct);
        using var body = new MemoryStream();
        Span<byte> buffer = stackalloc byte[64];
        int read;
        while ((read = source.Read(buffer)) > 0)
        {
            body.Write(buffer[..read]);
        }

        return System.Text.Encoding.UTF8.GetString(body.ToArray());
    }
}
