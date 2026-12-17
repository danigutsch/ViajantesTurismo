using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Branding;
using SharedKernel.Branding.EntityFrameworkCore;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Branding;

/// <summary>One Branding store with its own PostgreSQL unit of work.</summary>
internal sealed class BrandingStoreLease(ServiceProvider provider, AsyncServiceScope scope)
    : IAsyncDisposable
{
    /// <summary>Gets the settings store of this lease.</summary>
    public IBrandingSettingsStore Settings { get; } = scope.ServiceProvider.GetRequiredService<IBrandingSettingsStore>();

    /// <summary>Gets the revision store of this lease.</summary>
    public IBrandingSettingsRevisionStore Revisions { get; } = scope.ServiceProvider.GetRequiredService<IBrandingSettingsRevisionStore>();

    /// <summary>Starts the default settings at revision 1 when no revision exists.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="true" /> when this call created the first revision.</returns>
    public async Task<bool> Bootstrap(CancellationToken ct) =>
        await scope.ServiceProvider.BootstrapBrandingRevisions<BrandingDbContext>(ct);

    /// <summary>Disposes the service scope and then the service provider.</summary>
    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
    }
}
