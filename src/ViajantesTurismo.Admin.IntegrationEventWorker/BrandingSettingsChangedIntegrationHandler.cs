using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Branding.Projection;
using SharedKernel.Branding.IntegrationEvents;

namespace ViajantesTurismo.Admin.IntegrationEventWorker;

/// <summary>Delivers Branding settings revisions to the Admin Branding projection.</summary>
internal sealed class BrandingSettingsChangedIntegrationHandler(BrandingProjectionApplier applier)
    : IIntegrationEventHandler<BrandingSettingsChangedIntegrationEvent>
{
    /// <inheritdoc />
    public async ValueTask Handle(BrandingSettingsChangedIntegrationEvent integrationEvent, CancellationToken ct) =>
        await applier.Apply(integrationEvent, ct).ConfigureAwait(false);
}
