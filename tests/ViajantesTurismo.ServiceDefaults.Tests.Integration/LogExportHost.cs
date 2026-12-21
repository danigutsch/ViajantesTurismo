using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

/// <summary>A host with the application defaults that exports its log records to an in-memory collection.</summary>
internal sealed class LogExportHost : IDisposable
{
    private readonly ConcurrentQueue<CapturedLogRecord> exportedLogs = new();
    private readonly HostDefaults host;

    /// <summary>Builds the host.</summary>
    public LogExportHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = string.Empty;
        HostDefaults.Add(builder);
        builder.Logging.AddOpenTelemetry(logging =>
            logging.AddProcessor(_ => new SimpleLogRecordExportProcessor(new CollectingLogRecordExporter(exportedLogs))));
        host = HostDefaults.Build(builder);
    }

    /// <summary>Gets the log records exported so far.</summary>
    public IReadOnlyCollection<CapturedLogRecord> ExportedLogs => exportedLogs;

    /// <summary>Gets the logger for the category whose records the test expects.</summary>
    /// <typeparam name="TCategory">The category that identifies the expected log records.</typeparam>
    public ILogger<TCategory> Logger<TCategory>() => host.Logger<TCategory>();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();
}
