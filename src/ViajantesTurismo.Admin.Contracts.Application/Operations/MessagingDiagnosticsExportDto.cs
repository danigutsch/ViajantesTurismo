namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>A metadata-only diagnostics export for one event, without bodies, errors or claim owners.</summary>
public sealed record MessagingDiagnosticsExportDto
{
    /// <summary>Gets the exported event identifier.</summary>
    public required string EventId
    {
        get; init;
    }

    /// <summary>Gets when the Admin API assembled the export.</summary>
    public required DateTimeOffset ExportedAtUtc
    {
        get; init;
    }

    /// <summary>Gets the retained Admin outbox metadata, when the outbox still holds the event.</summary>
    public required OutboxDeliveryRowDto? Outbox
    {
        get; init;
    }

    /// <summary>Gets the unfinished Catalog delivery metadata for the event.</summary>
    public required IReadOnlyList<CatalogDeliveryRowDto> CatalogDeliveries
    {
        get; init;
    }
}
