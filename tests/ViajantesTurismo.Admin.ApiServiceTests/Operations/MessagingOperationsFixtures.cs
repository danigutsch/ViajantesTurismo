using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.ApiServiceTests.Operations;

/// <summary>Builds the shared requests and empty pages used by the messaging operations endpoint tests.</summary>
internal static class MessagingOperationsFixtures
{
    /// <summary>The reason recorded for every confirmed test control.</summary>
    internal const string Reason = "Investigating a stuck delivery.";

    /// <summary>Creates a confirmed control with a fresh request identifier.</summary>
    internal static CreateMessagingControlDto Confirmed() => new()
    {
        RequestId = Guid.CreateVersion7(),
        Confirmed = true,
        Reason = Reason,
    };

    /// <summary>Creates an empty Catalog delivery page.</summary>
    internal static GetCatalogDeliveryPageDto EmptyCatalogPage() => new()
    {
        Rows = [],
        NextRecordedAt = null,
        NextStorageId = null,
    };

    /// <summary>Creates an empty outbox page.</summary>
    internal static GetOutboxDeliveryPageDto EmptyOutboxPage() => new()
    {
        Rows = [],
        NextRecordedAt = null,
        NextStorageId = null,
    };
}
