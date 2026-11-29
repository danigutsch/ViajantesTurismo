namespace ViajantesTurismo.Management.Web.Components.Pages.Operations;

/// <summary>One retained, metadata-only event in a workflow trace.</summary>
/// <param name="OccurredAt">When the source recorded the event.</param>
/// <param name="Source">The store that retained the event.</param>
/// <param name="Description">The recorded transition, without stored errors.</param>
/// <param name="EventId">The related event identifier.</param>
internal sealed record WorkflowTraceEntry(DateTimeOffset OccurredAt, string Source, string Description, string EventId);
