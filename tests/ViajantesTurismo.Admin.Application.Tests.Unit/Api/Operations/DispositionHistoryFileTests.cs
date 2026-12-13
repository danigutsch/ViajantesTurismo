using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.MalwareScanning;
using SharedKernel.Results;
using SharedKernel.Testing;
using SharedKernel.Testing.Logging;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Api.Operations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class DispositionHistoryFileTests
{
    private const string Json = ContractConstants.DispositionHistoryExportContentType;
    private const string InvalidFileDetail = "The disposition history export file is invalid.";

    [Fact]
    public async Task A_written_export_reads_back_unchanged_after_the_scanner_saw_the_exact_bytes()
    {
        // Arrange
        var export = DispositionHistoryFileTestData.Export();
        var bytes = DispositionHistoryFileTestData.Bytes(export);
        using var body = new GatedChunkReadStream(bytes, 512);
        body.ReleaseAll();
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, "application/json; charset=utf-8", scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var file = result.Value;
        file.Entries.ShouldBe(export.Entries);
        (file.Format, file.FormatVersion, file.ExportedAt, file.Since, file.Watermark, file.EntryCount, file.ContentSha256, file.KeyId, file.AuthenticationTag)
            .ShouldBe((export.Format, export.FormatVersion, export.ExportedAt, export.Since, export.Watermark, export.EntryCount, export.ContentSha256, export.KeyId, export.AuthenticationTag));
        DispositionHistoryFileTestData.Open(file).IsSuccess.ShouldBeTrue();
        scanner.LastScan.ShouldNotBeNull().Content.ToArray().ShouldBe(bytes);
    }

    [Fact]
    public void A_written_export_states_its_content_in_camel_case_JSON_and_takes_its_name_from_the_watermark()
    {
        // Arrange
        var export = DispositionHistoryFileTestData.Export();

        // Act
        var text = Encoding.UTF8.GetString(DispositionHistoryFileTestData.Bytes(export));
        var name = DispositionHistoryFile.FileName(export);

        // Assert
        text.ShouldStartWith("{\"format\":\"viajantes-turismo.document-disposition-history\",\"formatVersion\":2,", StringComparison.Ordinal);
        text.ShouldContain(
            $"\"entryCount\":{export.EntryCount},\"contentSha256\":\"{export.ContentSha256}\",\"keyId\":\"test-2026-11\",\"authenticationTag\":\"{export.AuthenticationTag}\"",
            StringComparison.Ordinal);
        name.ShouldBe("document-disposition-history-20261129T100000Z.json");
    }

    [Fact]
    public void An_export_too_large_to_replay_is_not_written()
    {
        // Arrange
        var export = DispositionHistoryFileTestData.Export();
        var padded = export.Entries[0] with
        {
            IdempotencyScope = new string('s', 1024),
        };
        var oversized = export with
        {
            Entries = [.. Enumerable.Repeat(padded, 8 * 1024)],
        };

        // Act
        var result = DispositionHistoryFile.Write(oversized, DispositionHistoryFileTestData.Options);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("text/plain")]
    [InlineData("application/json, text/plain")]
    [InlineData("multipart/form-data; boundary=x")]
    public async Task A_body_that_is_not_declared_as_JSON_is_refused_without_being_read_or_scanned(string? contentType)
    {
        // Arrange
        using var body = new GatedChunkReadStream(DispositionHistoryFileTestData.Bytes(DispositionHistoryFileTestData.Export()), 512);
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, contentType, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scanner.CallCount.ShouldBe(0);
        body.LargestRequestedRead.ShouldBe(0);
    }

    [Fact]
    public async Task An_empty_body_is_refused_without_being_scanned()
    {
        // Arrange
        using var body = new MemoryStream();
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scanner.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_body_exactly_at_the_size_limit_is_read_and_scanned_before_its_content_is_refused()
    {
        // Arrange
        var content = new byte[ContractConstants.DispositionHistoryExportMaxFileBytes];
        Array.Fill(content, (byte)' ');
        using var body = new GatedChunkReadStream(content, 64 * 1024);
        body.ReleaseAll();
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Drain };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_body_one_byte_over_the_size_limit_is_refused_without_being_scanned()
    {
        // Arrange
        var content = new byte[ContractConstants.DispositionHistoryExportMaxFileBytes + 1];
        Array.Fill(content, (byte)' ');
        using var body = new GatedChunkReadStream(content, 64 * 1024);
        body.ReleaseAll();
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scanner.CallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("{\"format\":\"viajantes-turismo.document-disposition-history\",\"formatVersion\":\"marker-0001\"}")]
    [InlineData("not json marker-0001")]
    public async Task Content_that_is_not_an_export_is_refused_after_the_scan_without_echoing_it(string content)
    {
        // Arrange
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(content));
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var result = await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var details = result.ErrorDetails.ShouldNotBeNull();
        details.Detail.ShouldBe(InvalidFileDetail);
        details.ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["file"]);
        scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_file_the_scanner_rejects_is_refused_and_one_it_cannot_judge_is_unavailable()
    {
        // Arrange
        var bytes = DispositionHistoryFileTestData.Bytes(DispositionHistoryFileTestData.Export());
        using var rejectedBody = new MemoryStream(bytes);
        using var failedBody = new MemoryStream(bytes);
        var rejecting = new TestMalwareScanner { Result = MalwareScanResult.Rejected, ContentHandling = MalwareScanContentHandling.Capture };
        var failing = new TestMalwareScanner { Result = new MalwareScanResult(MalwareScanStatus.Failed), ContentHandling = MalwareScanContentHandling.Capture };

        // Act
        var rejected = await DispositionHistoryFile.Read(
            rejectedBody, Json, rejecting, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);
        var failed = await DispositionHistoryFile.Read(
            failedBody, Json, failing, DispositionHistoryFileTestData.Options, NullLogger.Instance, TestContext.Current.CancellationToken);

        // Assert
        rejected.Status.ShouldBe(ResultStatus.Invalid);
        rejected.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The disposition history export did not pass malware scanning.");
        failed.Status.ShouldBe(ResultStatus.Unavailable);
    }

    [Fact]
    public async Task A_scanner_failure_refuses_the_file_and_logs_only_the_failure_type()
    {
        // Arrange
        const string sensitiveText = "clamd refused marker-0001";
        using var body = new MemoryStream(DispositionHistoryFileTestData.Bytes(DispositionHistoryFileTestData.Export()));
        var scanner = TestMalwareScanner.Throwing(new IOException(sensitiveText));
        var logger = new RecordingLogger();

        // Act
        var result = await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, logger, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.EventId.Name.ShouldBe("DispositionHistoryScannerFailed");
        entry.State.ShouldContain(value => value.Key == "FailureType" && Equals(value.Value, nameof(IOException)));
        entry.Message.ShouldNotContain(sensitiveText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cancelled_request_stops_the_read_of_a_stalled_body()
    {
        // Arrange
        using var body = new GatedChunkReadStream(DispositionHistoryFileTestData.Bytes(DispositionHistoryFileTestData.Export()), 512);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };
        await cancellation.CancelAsync();

        // Act
        Func<Task> read = async () => await DispositionHistoryFile.Read(
            body, Json, scanner, DispositionHistoryFileTestData.Options, NullLogger.Instance, cancellation.Token);

        // Assert
        await read.ShouldThrow<OperationCanceledException>();
        scanner.CallCount.ShouldBe(0);
    }
}
