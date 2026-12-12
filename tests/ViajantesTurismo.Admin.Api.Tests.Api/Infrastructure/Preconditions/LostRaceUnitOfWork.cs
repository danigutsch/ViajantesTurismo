using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Preconditions;

/// <summary>Fails every save as the write context does when another command changed the record first.</summary>
internal sealed class LostRaceUnitOfWork : IUnitOfWork
{
    /// <inheritdoc />
    public Task SaveEntities(CancellationToken ct) => Task.FromException(new ConcurrencyConflictException(new InvalidOperationException("The version changed.")));
}
