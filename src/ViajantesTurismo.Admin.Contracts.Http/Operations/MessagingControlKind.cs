namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Identifies one confirmed and audited messaging control a caller can request.</summary>
public enum MessagingControlKind
{
    /// <summary>Loads the stored body of an Admin outbox message.</summary>
    OutboxBody,

    /// <summary>Loads the stored body of an unfinished Catalog delivery.</summary>
    CatalogDeliveryBody,

    /// <summary>Requeues a terminal Catalog delivery.</summary>
    Requeue,

    /// <summary>Exports metadata-only diagnostics for one event.</summary>
    Export,
}
