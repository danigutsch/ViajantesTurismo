using Microsoft.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Coordinates durable tour withdrawal and completion outbox entries.</summary>
internal sealed class EfCatalogTourRetirementStore(
    CatalogDbContext dbContext,
    IIntegrationEventOutbox outbox,
    TimeProvider clock) : ICatalogTourRetirementStore
{
    /// <inheritdoc />
    public async ValueTask Withdraw(CatalogTourRetired retirement, CancellationToken ct)
    {
        var existing = await dbContext.CatalogTourRetirements.AsNoTracking()
            .SingleOrDefaultAsync(row => row.AdminTourId == retirement.AdminTourId, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            EnsureMatchingRetirement(retirement, existing);
            return;
        }

        var marker = new CatalogTourRetirementEntity
        {
            AdminTourId = retirement.AdminTourId,
            RetirementId = retirement.RetirementId,
            WithdrawnAt = clock.GetUtcNow()
        };
        dbContext.CatalogTourRetirements.Add(marker);
        var completion = new CatalogTourRetirementAppliedIntegrationEvent(
            retirement.RetirementId, marker.WithdrawnAt, retirement.AdminTourId, retirement.RetirementId);
        await outbox.Enqueue(completion, ct).ConfigureAwait(false);
        await dbContext.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static void EnsureMatchingRetirement(CatalogTourRetired retirement, CatalogTourRetirementEntity existing)
    {
        if (existing.RetirementId != retirement.RetirementId)
        {
            throw new InvalidOperationException("The Catalog tour already has a different retirement marker.");
        }
    }
}
