namespace ViajantesTurismo.Admin.Application.Operations;

/// <summary>Defines the confirmed and audited controls an Admin can apply to one durable message.</summary>
public enum MessagingControlAction
{
    /// <summary>Loads the stored body of an Admin outbox message.</summary>
    ReadOutboxBody,

    /// <summary>Loads the stored body of an unfinished Admin-to-Catalog delivery.</summary>
    ReadCatalogDeliveryBody,

    /// <summary>Returns a terminal Admin-to-Catalog delivery to ordinary delivery with a fresh attempt budget.</summary>
    RequeueCatalogDelivery,

    /// <summary>Assembles the metadata-only diagnostics export for one event.</summary>
    ExportDiagnostics,
}
