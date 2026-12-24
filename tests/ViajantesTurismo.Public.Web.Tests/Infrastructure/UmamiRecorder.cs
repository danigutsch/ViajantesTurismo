using System.Threading.Channels;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Stands in for Umami and keeps the page views the site sends, in the order they arrive.</summary>
internal sealed class UmamiRecorder : HttpMessageHandler
{
    private readonly Channel<string> _pageViews = Channel.CreateUnbounded<string>();

    /// <summary>Waits for the next page view and returns its JSON body.</summary>
    public async Task<string> NextPageView(CancellationToken ct)
        => await _pageViews.Reader.ReadAsync(ct);

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        await _pageViews.Writer.WriteAsync(body, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}
