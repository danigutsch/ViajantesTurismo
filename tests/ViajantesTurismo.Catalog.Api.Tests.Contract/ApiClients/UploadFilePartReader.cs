using System.Text;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Reads only the file part of a multipart upload, the way a transport that streams each part separately does.</summary>
internal static class UploadFilePartReader
{
    /// <summary>Reads the file part with asynchronous array reads and returns it as UTF-8 text.</summary>
    public static string ReadInArrays(HttpRequestMessage request, CancellationToken ct)
    {
        using var part = OpenFilePart(request, ct);
        return ReadInArrays(part, ct);
    }

    /// <summary>Reads the file part with asynchronous array reads, rewinds it and reads it again; returns both passes as UTF-8 text.</summary>
    public static (string First, string Second) ReadInArraysTwice(HttpRequestMessage request, CancellationToken ct)
    {
        using var part = OpenFilePart(request, ct);
        var first = ReadInArrays(part, ct);
        part.Seek(0, SeekOrigin.Begin);
        return (first, ReadInArrays(part, ct));
    }

    /// <summary>Reads the file part with synchronous span reads and returns it as UTF-8 text.</summary>
    public static string ReadInSpans(HttpRequestMessage request, CancellationToken ct)
    {
        using var part = OpenFilePart(request, ct);
        using var body = new MemoryStream();
        Span<byte> buffer = stackalloc byte[4];
        int read;
        while ((read = part.Read(buffer)) > 0)
        {
            body.Write(buffer[..read]);
        }

        return Encoding.UTF8.GetString(body.ToArray());
    }

    private static Stream OpenFilePart(HttpRequestMessage request, CancellationToken ct) =>
        request.Content.ShouldBeOfType<MultipartFormDataContent>().OfType<StreamContent>().ShouldHaveSingleItem().ReadAsStream(ct);

    private static string ReadInArrays(Stream part, CancellationToken ct)
    {
        using var body = new MemoryStream();
        var buffer = new byte[4];
        int read;
        while ((read = part.ReadAsync(buffer, 0, buffer.Length, ct).GetAwaiter().GetResult()) > 0)
        {
            body.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(body.ToArray());
    }
}
