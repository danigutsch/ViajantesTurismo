using System.Text.Json;
using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Names the versioned durable event types of the Catalog tour events and creates their serializer.</summary>
internal static class CatalogEventSerializer
{
    /// <summary>The persisted type for a new draft tour.</summary>
    internal const string CatalogTourDraftCreatedEventType = "catalog.tours.draft-created.v1";

    /// <summary>The persisted type for an edit of the public presentation.</summary>
    internal const string CatalogTourPresentationChangedEventType = "catalog.tours.presentation-changed.v1";

    /// <summary>The persisted type for an applied Gallery placement.</summary>
    internal const string CatalogTourGalleryChangedEventType = "catalog.tours.gallery-changed.v1";

    /// <summary>The persisted type for a Gallery placement rejected after publication.</summary>
    internal const string CatalogTourGalleryIntentRejectedEventType = "catalog.tours.gallery-intent-rejected.v1";

    /// <summary>The persisted type for the publication of a tour.</summary>
    internal const string CatalogTourPublishedEventType = "catalog.tours.published.v1";

    /// <summary>The persisted type for the end of a publication.</summary>
    internal const string CatalogTourUnpublishedEventType = "catalog.tours.unpublished.v1";

    /// <summary>The persisted type for retirement of a Catalog tour.</summary>
    internal const string CatalogTourRetiredEventType = "catalog.tours.retired.v1";

    /// <summary>Creates the serializer that maps every Catalog tour event to its durable type name and JSON payload.</summary>
    /// <returns>A serializer that rejects a creation event without a canonical initial slug.</returns>
    internal static RegisteredEventSerializer Create()
    {
        var context = CatalogEventJsonContext.Default;

        return RegisteredEventSerializer.CreateBuilder()
            .Add(CatalogTourDraftCreatedEventType, context.CatalogTourDraftCreated, ValidateDraftCreated)
            .Add(CatalogTourPresentationChangedEventType, context.CatalogTourPresentationChanged)
            .Add(CatalogTourGalleryChangedEventType, context.CatalogTourGalleryChanged)
            .Add(CatalogTourGalleryIntentRejectedEventType, context.CatalogTourGalleryIntentRejected)
            .Add(CatalogTourPublishedEventType, context.CatalogTourPublished)
            .Add(CatalogTourUnpublishedEventType, context.CatalogTourUnpublished)
            .Add(CatalogTourRetiredEventType, context.CatalogTourRetired)
            .Build();
    }

    private static void ValidateDraftCreated(CatalogTourDraftCreated draftCreated)
    {
        if (!CatalogTourSlug.IsCanonical(draftCreated.InitialSlug))
        {
            throw new JsonException("Catalog tour creation events require a canonical initial slug.");
        }
    }
}
