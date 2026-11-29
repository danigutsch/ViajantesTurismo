namespace ViajantesTurismo.Catalog.Application.Gallery;

/// <summary>Names the audited, read-only Gallery operations an Admin can perform.</summary>
public enum GalleryOperationsAccess
{
    /// <summary>Viewed one placement in the saga viewer.</summary>
    PlacementViewed,

    /// <summary>Traced the pending wakes that carry one workflow identifier.</summary>
    WorkflowTraced,

    /// <summary>Downloaded the redacted diagnostics export for one placement.</summary>
    DiagnosticsExported,
}
