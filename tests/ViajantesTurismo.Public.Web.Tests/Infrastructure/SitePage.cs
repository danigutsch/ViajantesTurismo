using System.Net.Http.Headers;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>One answer of the public site with its body already read.</summary>
/// <param name="response">The HTTP answer.</param>
/// <param name="text">The body as text.</param>
internal sealed class SitePage(HttpResponseMessage response, string text) : IDisposable
{
    /// <summary>The HTTP answer, for assertions that read it whole.</summary>
    public HttpResponseMessage Response => response;

    /// <summary>The status code.</summary>
    public HttpStatusCode StatusCode => response.StatusCode;

    /// <summary>The response headers.</summary>
    public HttpResponseHeaders Headers => response.Headers;

    /// <summary>The body with its content headers.</summary>
    public HttpContent Content => response.Content;

    /// <summary>The body as sent.</summary>
    public string Text => text;

    /// <summary>The body with HTML character references decoded.</summary>
    public string DecodedText => WebUtility.HtmlDecode(text);

    /// <inheritdoc />
    public void Dispose() => response.Dispose();
}
