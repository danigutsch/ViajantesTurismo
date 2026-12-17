using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Creates the production document store over an in-memory Admin write context.</summary>
internal static class DocumentStoreTestData
{
    /// <summary>Creates a store that stages its audit evidence in the same context and knows no disposition hold.</summary>
    /// <param name="dbContext">The write context, whose model contains the document workflow.</param>
    public static DocumentStore CreateStore(AdminWriteDbContext dbContext) => new(
        dbContext,
        new DocumentWorkflowReader<AdminWriteDbContext>(dbContext),
        new DocumentWorkflowStore<AdminWriteDbContext>(
            dbContext, new NpgsqlConstraintViolationParser(), new DocumentLifecycleAuditTrailSink(dbContext)),
        new DocumentArtifactStore<AdminWriteDbContext>(dbContext),
        new DocumentArtifactReader<AdminWriteDbContext>(dbContext),
        new FakeDispositionHoldGuard());
}
