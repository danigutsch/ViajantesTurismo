using System.Globalization;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.Components.Pages.Operations;

/// <summary>Formats workflow trace values for display.</summary>
internal static class WorkflowTraceDisplay
{
    /// <summary>Gets the operator label of a placement state.</summary>
    internal static string StateLabel(CatalogGalleryPlacementStatusDto status) => status switch
    {
        CatalogGalleryPlacementStatusDto.RejectedAfterPublication => "Rejected after publication",
        CatalogGalleryPlacementStatusDto.ClosedByRetirement => "Closed by retirement",
        _ => status.ToString(),
    };

    /// <summary>Formats an optional UTC time.</summary>
    internal static string FormatTime(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("u", CultureInfo.InvariantCulture) ?? "None";
}
