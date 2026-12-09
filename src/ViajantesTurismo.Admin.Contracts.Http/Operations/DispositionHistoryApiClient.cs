using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Polly.CircuitBreaker;
using Polly.Timeout;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Runs the watermark, export and replay operations of the document disposition history.</summary>
/// <param name="httpClient">The configured Admin API client.</param>
public sealed partial class DispositionHistoryApiClient(HttpClient httpClient) : IDispositionHistoryApiClient
{
    private const string Route = "/api/v1/operations/disposition-history";
    private const string RoundTripFormat = "O";
    private const string FallbackFileName = "document-disposition-history.json";

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDispositionWatermarkDto>> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct)
    {
        var json = DispositionHistoryApiClientJsonContext.Default;
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{Route}/watermarks", UriKind.Relative))
        {
            Content = JsonContent.Create(
                new CreateDocumentDispositionWatermarkDto { CompleteThrough = completeThrough.ToUniversalTime() },
                json.CreateDocumentDispositionWatermarkDto),
        };
        return await HttpOutcomeMapper.Send(
            httpClient,
            message,
            HttpStatusCode.OK,
            json.GetDocumentDispositionWatermarkDto,
            json.ContractValidationProblemDto,
            validateValue: static watermark => watermark.Id != Guid.Empty,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<DispositionHistoryExportFile>> Export(DateTimeOffset? since, CancellationToken ct)
    {
        var path = since is { } start ? $"{Route}/export?since={Instant(start)}" : $"{Route}/export";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative));
        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is OperationCanceledException or TimeoutException or TimeoutRejectedException)
        {
            return new HttpOutcome<DispositionHistoryExportFile> { Kind = HttpOutcomeKind.TimedOut };
        }
        catch (Exception exception) when (exception is HttpRequestException or BrokenCircuitException)
        {
            return new HttpOutcome<DispositionHistoryExportFile> { Kind = HttpOutcomeKind.TransportFailure };
        }

        // This method owns the response until the export file takes it over.
        var handedOver = false;
        try
        {
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return HttpOutcomeMapper.Status<DispositionHistoryExportFile>(Refusal(response.StatusCode), response.StatusCode);
            }

            if (!string.Equals(
                    response.Content.Headers.ContentType?.MediaType,
                    ContractConstants.DispositionHistoryExportContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                return HttpOutcomeMapper.Status<DispositionHistoryExportFile>(HttpOutcomeKind.UnsupportedContentType, response.StatusCode);
            }

            var content = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var file = new DispositionHistoryExportFile(response, content, FileName(response.Content.Headers.ContentDisposition));
            handedOver = true;
            return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, file);
        }
        finally
        {
            if (!handedOver)
            {
                response.Dispose();
            }
        }
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, Stream file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);

        var json = DispositionHistoryApiClientJsonContext.Default;
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue(ContractConstants.DispositionHistoryExportContentType);
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri($"{Route}/replay?backupPoint={Instant(backupPoint)}", UriKind.Relative))
        {
            Content = content,
        };
        return await HttpOutcomeMapper.Send(
            httpClient,
            message,
            HttpStatusCode.OK,
            json.GetDocumentDispositionReplayDto,
            json.ContractValidationProblemDto,
            validateValue: IsReadable,
            ct).ConfigureAwait(false);
    }

    private static string Instant(DateTimeOffset value) =>
        Uri.EscapeDataString(value.ToUniversalTime().ToString(RoundTripFormat, CultureInfo.InvariantCulture));

    private static HttpOutcomeKind Refusal(HttpStatusCode status) => status switch
    {
        HttpStatusCode.BadRequest => HttpOutcomeKind.ValidationProblem,
        HttpStatusCode.Unauthorized => HttpOutcomeKind.Unauthorized,
        HttpStatusCode.Forbidden => HttpOutcomeKind.Forbidden,
        HttpStatusCode.Conflict => HttpOutcomeKind.Conflict,
        HttpStatusCode.NotFound => HttpOutcomeKind.NotFound,
        _ => HttpOutcomeKind.UnexpectedStatus,
    };

    // The name becomes a Content-Disposition of the Management Web response, so only the shape the Admin API produces passes.
    private static string FileName(ContentDispositionHeaderValue? disposition)
    {
        var name = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"');
        return name is not null && ExportFileName().IsMatch(name) ? name : FallbackFileName;
    }

    private static bool IsReadable(GetDocumentDispositionReplayDto summary) =>
        summary is { Applied: >= 0, AlreadyApplied: >= 0, AlreadyPresent: >= 0, RegenerationRequired: >= 0, Kinds: not null, RegenerationLineageIds: not null }
        && summary.Kinds.All(static kind => kind is { Kind.Length: > 0, Applied: >= 0, AlreadyApplied: >= 0, RegenerationRequired: >= 0 });

    [GeneratedRegex(@"^document-disposition-history-[0-9]{8}T[0-9]{6}Z\.json\z", RegexOptions.CultureInvariant)]
    private static partial Regex ExportFileName();
}
