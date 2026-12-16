using SharedKernel.Testing;
using SharedKernel.Testing.Logging;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Api.Operations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class DispositionHistoryFileScanCancellationTests
{
    [Fact]
    public async Task A_request_cancelled_during_the_scan_is_cancelled_and_not_reported_as_a_scanner_failure()
    {
        // Arrange
        using var body = new MemoryStream(DispositionHistoryFileTestData.Bytes(DispositionHistoryFileTestData.Export()));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scanner = new TestMalwareScanner { OnScan = async (_, _, _) => await cancellation.CancelAsync() };
        var logger = new RecordingLogger();

        // Act
        Func<Task> read = async () => await DispositionHistoryFile.Read(
            body, ContractConstants.DispositionHistoryExportContentType, scanner, DispositionHistoryFileTestData.Options, logger, cancellation.Token);

        // Assert
        await read.ShouldThrow<OperationCanceledException>();
        scanner.CallCount.ShouldBe(1);
        logger.Records.ShouldBeEmpty();
    }
}
