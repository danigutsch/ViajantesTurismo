using ViajantesTurismo.Admin.Application;

namespace ViajantesTurismo.Admin.Testing.Fakes;

public sealed class FailingFirstSaveUnitOfWork(Exception exception, IUnitOfWork inner) : IUnitOfWork
{
    private bool failed;

    public async Task SaveEntities(CancellationToken ct)
    {
        if (failed)
        {
            await inner.SaveEntities(ct);
            return;
        }

        failed = true;
        throw exception;
    }
}
