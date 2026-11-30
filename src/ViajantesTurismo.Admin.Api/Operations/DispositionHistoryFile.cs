using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Net.Http.Headers;
using SharedKernel.IO;
using SharedKernel.MalwareScanning;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>
/// Writes a disposition history export as its JSON file and reads an uploaded file back. Reading bounds the bytes it
/// accepts while it receives them, scans them before it parses them and never logs or echoes them. The checks of what the
/// file states (format version, entry count, content hash, entries) belong to the replay, not to this reader.
/// </summary>
internal static class DispositionHistoryFile
{
    private const string FileField = "file";
    private const string InvalidFileMessage = "Upload a disposition history export produced by this application.";
    private const string ScannerRejectedMessage = "The disposition history export did not pass malware scanning.";
    private const string ScannerUnavailableMessage = "The disposition history export scanner is unavailable.";

    /// <summary>
    /// Largest upload held in memory before a longer one spools to a private temporary file that the lease deletes. Most
    /// exports are far smaller than the eight mebibyte maximum, so they stay in memory.
    /// </summary>
    private const int SpoolMemoryThresholdBytes = 1_048_576;

    /// <summary>Serializes the export. An export whose file would exceed the upload limit of a replay is refused.</summary>
    /// <param name="export">The export.</param>
    /// <param name="options">The JSON options of the API.</param>
    /// <returns>The file bytes, or a conflict that asks for a later start.</returns>
    public static Result<ReadOnlyMemory<byte>> Write(DocumentDispositionHistoryExportDto export, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(options);

        var bytes = JsonSerializer.SerializeToUtf8Bytes(export, TypeInfo(options));
        return bytes.LongLength > ContractConstants.DispositionHistoryExportMaxFileBytes
            ? Result.Conflict<ReadOnlyMemory<byte>>("The disposition history export exceeds the size one file may have; export from a later start.")
            : Result.Ok<ReadOnlyMemory<byte>>(bytes);
    }

    /// <summary>Returns the server-chosen download name of an export, built from its completeness point only.</summary>
    /// <param name="export">The export.</param>
    /// <returns>The file name.</returns>
    public static string FileName(DocumentDispositionHistoryExportDto export)
    {
        ArgumentNullException.ThrowIfNull(export);

        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"document-disposition-history-{export.Watermark.CompleteThrough.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}.json");
    }

    /// <summary>
    /// Reads an uploaded export: the declared media type must be JSON, the bytes are counted against the limit while they
    /// are received, an empty or oversized body is refused, and the scanner must pass the exact bytes before they are parsed.
    /// </summary>
    /// <param name="body">The request body; it is read once and not disposed.</param>
    /// <param name="contentType">The declared content type.</param>
    /// <param name="scanner">The malware scanner.</param>
    /// <param name="options">The JSON options of the API.</param>
    /// <param name="logger">The logger, which receives the failure type of a failed scan and nothing of the file.</param>
    /// <param name="ct">The request cancellation token.</param>
    /// <returns>The file as stated, a validation failure, or unavailability when the scanner cannot decide.</returns>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Untrusted uploads must fail closed when a scanner implementation cannot make a decision.")]
    public static async Task<Result<DocumentDispositionHistoryExportDto>> Read(
        Stream body,
        string? contentType,
        IMalwareScanner scanner,
        JsonSerializerOptions options,
        ILogger logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        if (!IsJson(contentType))
        {
            return InvalidFile();
        }

        SeekableContent lease;
        try
        {
            lease = await SeekableContent.Create(body, ContractConstants.DispositionHistoryExportMaxFileBytes, SpoolMemoryThresholdBytes, ct)
                .ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            return InvalidFile();
        }

        await using var ownedLease = lease.ConfigureAwait(false);
        var content = lease.Content;
        if (content.Length == 0)
        {
            return InvalidFile();
        }

        MalwareScanResult scanResult;
        try
        {
            scanResult = await scanner.Scan(content, content.Length, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.DispositionHistoryScannerFailed(exception.GetType().Name);
            return Result.Unavailable<DocumentDispositionHistoryExportDto>(ScannerUnavailableMessage);
        }

        if (scanResult.Status is MalwareScanStatus.Rejected)
        {
            return Result.Invalid<DocumentDispositionHistoryExportDto>(ScannerRejectedMessage, FileField, ScannerRejectedMessage);
        }

        if (scanResult.Status is not (MalwareScanStatus.Passed or MalwareScanStatus.Disabled))
        {
            return Result.Unavailable<DocumentDispositionHistoryExportDto>(ScannerUnavailableMessage);
        }

        content.Position = 0;
        try
        {
            var file = await JsonSerializer.DeserializeAsync(content, TypeInfo(options), ct).ConfigureAwait(false);
            return file is null ? InvalidFile() : Result.Ok(file);
        }
        catch (JsonException)
        {
            return InvalidFile();
        }
    }

    private static JsonTypeInfo<DocumentDispositionHistoryExportDto> TypeInfo(JsonSerializerOptions options) =>
        options.GetTypeInfo<DocumentDispositionHistoryExportDto>();

    // The declared type is a claim: parameters such as charset are ignored and the JSON parser decides what the bytes are.
    private static bool IsJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
        && string.Equals(mediaType.MediaType.Value, ContractConstants.DispositionHistoryExportContentType, StringComparison.OrdinalIgnoreCase);

    private static Result<DocumentDispositionHistoryExportDto> InvalidFile() =>
        Result.Invalid<DocumentDispositionHistoryExportDto>("The disposition history export file is invalid.", FileField, InvalidFileMessage);
}
