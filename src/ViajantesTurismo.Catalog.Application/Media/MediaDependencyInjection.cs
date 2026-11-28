using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SharedKernel.Idempotency;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Provides extension methods for Catalog media application services.
/// </summary>
public static class MediaDependencyInjection
{
    /// <summary>
    /// Adds Catalog media application services.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The configured service collection.</returns>
    public static IServiceCollection AddCatalogMediaApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<MediaUploadValidationOptions>()
            .BindConfiguration(MediaUploadValidationOptions.SectionName)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IValidateOptions<MediaUploadValidationOptions>,
                MediaUploadValidationOptionsValidator>());
        services.TryAddSingleton<IMediaUploadValidator>(sp => new MediaUploadValidator(sp.GetRequiredService<IOptions<MediaUploadValidationOptions>>().Value));
        services.TryAddScoped<CatalogGalleryMutationGuard>();
        services.TryAddScoped<MediaImageUploadIntake>();
        services.TryAddScoped<MediaImageAccessibilityDraftService>();
        services.TryAddScoped<PhotoCreditReviewService>();
        services.TryAddScoped<MediaObjectReconciliationService>();
        services.TryAddScoped<MediaImageOriginalStoredIntegrationHandler>();
        services.TryAddScoped<IIntegrationEventHandler<MediaImageOriginalStoredIntegrationEvent>>(sp =>
            new IdempotentIntegrationHandler<MediaImageOriginalStoredIntegrationEvent>(
                sp.GetRequiredService<MediaImageOriginalStoredIntegrationHandler>(),
                sp.GetRequiredService<IIdempotencyStore>(),
                sp.GetRequiredService<IOptions<IntegrationEventOptions>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ICatalogInboxDuplicateRecorder>()));
        JsonTypeInfo<MediaImageOriginalStoredIntegrationEvent> mediaImageOriginalStoredJsonTypeInfo =
            CatalogIntegrationEventJsonContext.Default.MediaImageOriginalStoredIntegrationEvent;
        services.AddIntegrationEventConsumer(
            MediaImageOriginalStoredIntegrationEvent.EventType,
            mediaImageOriginalStoredJsonTypeInfo);

        return services;
    }
}
