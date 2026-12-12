using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

/// <summary>Observes the trace ID on the real transport deferral log without collecting the log body or attributes.</summary>
internal sealed class BrandingWorkerRetryTraceExporter(TaskCompletionSource<ActivityTraceId> trace) : BaseExporter<LogRecord>
{
    /// <inheritdoc />
    public override ExportResult Export(in Batch<LogRecord> batch)
    {
        foreach (var record in batch)
        {
            if (record.EventId.Id == 2103
                && record.EventId.Name == "MessageHandlingDeferred"
                && record.CategoryName?.StartsWith(
                    "SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore.PostgreSqlIntegrationEventTransportConsumer",
                    StringComparison.Ordinal) == true
                && record.TraceId != default)
            {
                trace.TrySetResult(record.TraceId);
            }
        }

        return ExportResult.Success;
    }
}
