namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>A disposition history export as the Admin API streams it. It owns the response and its content stream.</summary>
public sealed class DispositionHistoryExportFile : IAsyncDisposable
{
    private readonly HttpResponseMessage _response;

    /// <summary>Takes ownership of the response and its content stream.</summary>
    /// <param name="response">The Admin API response that owns the connection.</param>
    /// <param name="content">The export bytes, read once and forward only.</param>
    /// <param name="fileName">The download name of the export.</param>
    internal DispositionHistoryExportFile(HttpResponseMessage response, Stream content, string fileName)
    {
        _response = response;
        Content = content;
        FileName = fileName;
    }

    /// <summary>Gets the export bytes, read once and forward only.</summary>
    public Stream Content
    {
        get;
    }

    /// <summary>Gets the download name: the name the Admin API chose when it has the expected shape, otherwise a fixed name.</summary>
    public string FileName
    {
        get;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            await Content.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _response.Dispose();
        }
    }
}
