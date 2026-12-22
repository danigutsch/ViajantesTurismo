using System.Text.Json;
using SharedKernel.Results;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Api.Operations;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

/// <summary>Builds synthetic disposition history export files for the file reader and writer tests.</summary>
internal static class DispositionHistoryFileTestData
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the JSON options the Admin API serializes its contracts with.</summary>
    public static JsonSerializerOptions Options
    {
        get;
    } = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = AppJsonSerializerContext.Default,
    };

    /// <summary>Creates a valid export with one entry of every disposition kind.</summary>
    public static DocumentDispositionHistoryExportDto Export()
    {
        var entries = DocumentDispositionExportTestData.OneOfEachKind(Guid.CreateVersion7(), BackupPoint.AddMinutes(1));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var export = DocumentDispositionHistoryExport.From(DocumentDispositionTestData.Snapshot(BackupPoint, watermark, entries), BackupPoint.AddHours(3), DocumentDispositionExportTestData.Key);
        return DocumentDispositionHistoryExportMapper.MapToDto(export.Value);
    }

    /// <summary>Creates a scanner that keeps the bytes it receives and passes them.</summary>
    public static TestMalwareScanner CapturingScanner() => new() { ContentHandling = MalwareScanContentHandling.Capture };

    /// <summary>Serializes an export as the API writes it.</summary>
    public static byte[] Bytes(DocumentDispositionHistoryExportDto export)
    {
        Result<ReadOnlyMemory<byte>> written = DispositionHistoryFile.Write(export, Options);
        return written.Value.ToArray();
    }

    /// <summary>Opens what a read returned, as the replay does.</summary>
    public static Result<DocumentDispositionHistorySnapshot> Open(DocumentDispositionHistoryExportDto file) =>
        DocumentDispositionHistoryExportMapper.MapToExport(file)?.Open(DocumentDispositionExportTestData.KeyRing)
        ?? DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionHistorySnapshot>();
}
