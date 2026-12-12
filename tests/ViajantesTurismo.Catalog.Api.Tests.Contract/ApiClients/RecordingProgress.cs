namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Records progress reports on the reporting thread, so a test can assert that none were made.</summary>
/// <param name="reports">The list that receives each reported value.</param>
internal sealed class RecordingProgress(List<long> reports) : IProgress<long>
{
    /// <inheritdoc />
    public void Report(long value) => reports.Add(value);
}
