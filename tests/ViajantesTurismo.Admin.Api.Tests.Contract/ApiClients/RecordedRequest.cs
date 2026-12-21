namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>One request that a <see cref="RecordedApi" /> received, copied before the client disposed it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The escaped path and query of the request URI, or empty without a URI.</param>
/// <param name="Body">The request body as text, or <see langword="null" /> when the request has no content.</param>
/// <param name="ContentType">The content type of the body, or <see langword="null" /> when it has none.</param>
/// <param name="Headers">The request headers by name; the content headers are not included.</param>
internal sealed record RecordedRequest(
    string Method,
    string PathAndQuery,
    string? Body,
    string? ContentType,
    IReadOnlyDictionary<string, string[]> Headers)
{
    /// <summary>The method and path, for example <c>POST /api/v1/tours</c>.</summary>
    public string Line => $"{Method} {PathAndQuery}";

    /// <summary>The query of the request including its leading question mark, or empty without a query.</summary>
    public string Query
    {
        get
        {
            var start = PathAndQuery.IndexOf('?', StringComparison.Ordinal);
            return start < 0 ? string.Empty : PathAndQuery[start..];
        }
    }

    /// <summary>Gives the values of one request header.</summary>
    /// <param name="name">The header name, compared without regard to case.</param>
    /// <returns>The values, or none when the request did not send the header.</returns>
    public IReadOnlyList<string> HeaderValues(string name) => Headers.TryGetValue(name, out var values) ? values : [];
}
