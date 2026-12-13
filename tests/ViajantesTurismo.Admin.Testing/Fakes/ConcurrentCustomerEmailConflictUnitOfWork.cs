using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application;

namespace ViajantesTurismo.Admin.Testing.Fakes;

public sealed class ConcurrentCustomerEmailConflictUnitOfWork(
    FakeCustomerStore customerStore,
    string conflictingEmail) : IUnitOfWork
{
    public Task SaveEntities(CancellationToken ct)
    {
        customerStore.SeedEmail(conflictingEmail);
        return Task.FromException(new UniqueConstraintViolationException("customer.email", null));
    }
}
