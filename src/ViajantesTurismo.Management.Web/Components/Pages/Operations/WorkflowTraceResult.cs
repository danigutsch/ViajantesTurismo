using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.Components.Pages.Operations;

/// <summary>Combines the metadata-only sources that share one workflow identifier.</summary>
/// <param name="ObservedAt">When the trace was read.</param>
/// <param name="Placement">The Gallery placement whose original wake is the workflow, when found.</param>
/// <param name="PlacementAvailable">Whether the placement lookup returned an answer.</param>
/// <param name="NextWakeAttemptAt">The earliest scheduled wake retry, when one is pending.</param>
/// <param name="Candidates">The stuck-workflow signals to review.</param>
/// <param name="Timeline">The retained events in time order.</param>
/// <param name="Unavailable">The sources that could not be read.</param>
internal sealed record WorkflowTraceResult(
    DateTimeOffset ObservedAt,
    GetCatalogGalleryPlacementStatusDto? Placement,
    bool PlacementAvailable,
    DateTimeOffset? NextWakeAttemptAt,
    IReadOnlyList<string> Candidates,
    IReadOnlyList<WorkflowTraceEntry> Timeline,
    IReadOnlyList<string> Unavailable)
{
    /// <summary>Reads every source for the workflow and derives candidates and the timeline.</summary>
    internal static async Task<WorkflowTraceResult> Load(
        Guid workflowId, ICatalogGalleryOperationsApiClient gallery, IMessagingHealthApiClient messaging, DateTimeOffset observedAt)
    {
        var placement = await Read(() => gallery.ReadByOriginalWake(workflowId, CancellationToken.None));
        var wakes = await Read(() => gallery.ReadPendingWakesByWorkflow(workflowId, CancellationToken.None));
        var outbox = await Read(() => messaging.ReadOutboxDelivery(
            new OutboxDeliveryFilters { WorkflowCorrelationId = workflowId }, CancellationToken.None));
        var deliveries = await Read(() => messaging.ReadCatalogDelivery(
            new CatalogDeliveryFilters { WorkflowCorrelationId = workflowId }, CancellationToken.None));

        List<string> unavailable = [];
        var placementValue = Value(placement, "Gallery placement", unavailable, allowNotFound: true);
        var wakeRows = Value(wakes, "Gallery wakes", unavailable) ?? [];
        var outboxRows = Value(outbox, "Admin outbox", unavailable)?.Rows ?? [];
        var deliveryRows = Value(deliveries, "Catalog deliveries", unavailable)?.Rows ?? [];

        List<WorkflowTraceEntry> timeline = [];
        if (placementValue is { } found)
        {
            Add(timeline, found.AcceptedAt, "Gallery", "Placement accepted", found.IntentId.ToString("D"));
            Add(timeline, found.TerminalAt, "Gallery", $"Placement outcome: {WorkflowTraceDisplay.StateLabel(found.Status)}",
                found.TerminalEventId?.ToString("D") ?? found.IntentId.ToString("D"));
        }

        foreach (var wake in wakeRows)
        {
            Add(timeline, wake.RecordedAt, "Gallery outbox", "Wake queued", wake.EventId.ToString("D"));
            Add(timeline, wake.LastAttemptAt, "Gallery outbox", "Wake publication failed", wake.EventId.ToString("D"));
        }

        foreach (var row in outboxRows)
        {
            Add(timeline, row.RecordedAt, "Admin outbox", "Message queued", row.EventId);
            Add(timeline, row.LastAttemptAt, "Admin outbox", "Publication failed", row.EventId);
        }

        foreach (var row in deliveryRows)
        {
            Add(timeline, row.RecordedAt, "Catalog delivery", "Delivery received", row.EventId);
            Add(timeline, row.TerminalAt ?? row.LastAttemptAt, "Catalog delivery",
                row.TerminalAt is null ? "Consumption failed" : "Terminal consumption failure", row.EventId);
        }

        return new WorkflowTraceResult(
            observedAt,
            placementValue,
            placement is { Kind: HttpOutcomeKind.Succeeded or HttpOutcomeKind.NotFound },
            wakeRows.Select(static wake => wake.NextAttemptAt).Where(static next => next.HasValue).Min(),
            FindCandidates(placementValue, wakeRows, outboxRows, deliveryRows, observedAt),
            [.. timeline.OrderBy(static entry => entry.OccurredAt).ThenBy(static entry => entry.Source, StringComparer.Ordinal)],
            unavailable);
    }

    private static string[] FindCandidates(
        GetCatalogGalleryPlacementStatusDto? placement, IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto> wakes,
        IReadOnlyList<OutboxDeliveryRowDto> outbox, IReadOnlyList<CatalogDeliveryRowDto> deliveries, DateTimeOffset observedAt)
    {
        List<string> candidates = [];
        var pending = placement?.Status == CatalogGalleryPlacementStatusDto.Pending;
        if (pending && (placement!.HasRepeatedWakeRetryDue(observedAt)
            || wakes.Any(wake => wake.FailedAttempts >= GetCatalogGalleryPlacementStatusDto.MinimumRepeatedWakeFailures
                && wake.NextAttemptAt <= observedAt)))
        {
            candidates.Add("Repeated Gallery wake retry is due.");
        }

        if (pending && wakes.Count == 0 && placement!.OriginalWake?.PublishedAt is not null)
        {
            candidates.Add("The placement is pending, but no Gallery wake remains queued.");
        }

        if (outbox.Any(static row => row.Attempts > 0))
        {
            candidates.Add("An Admin outbox publication for this workflow is retrying.");
        }

        if (deliveries.Any(static row => row.TerminalAt is not null))
        {
            candidates.Add("A Catalog delivery for this workflow reached terminal failure.");
        }

        return [.. candidates];
    }

    private static async Task<HttpOutcome<T>?> Read<T>(Func<Task<HttpOutcome<T>>> read)
    {
        try
        {
            return await read();
        }
        catch (UserTokenUnavailableException)
        {
            return null;
        }
    }

    private static T? Value<T>(HttpOutcome<T>? outcome, string source, List<string> unavailable, bool allowNotFound = false)
        where T : class
    {
        if (outcome is { Kind: HttpOutcomeKind.Succeeded, Value: { } value })
        {
            return value;
        }

        if (!(allowNotFound && outcome is { Kind: HttpOutcomeKind.NotFound }))
        {
            unavailable.Add(source);
        }

        return null;
    }

    private static void Add(List<WorkflowTraceEntry> timeline, DateTimeOffset? occurredAt, string source, string description, string eventId)
    {
        if (occurredAt is { } time)
        {
            timeline.Add(new WorkflowTraceEntry(time, source, description, eventId));
        }
    }
}
