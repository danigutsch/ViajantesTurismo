using SharedKernel.Testing;
using SharedKernel.IntegrationTesting;
using SharedKernel.Npgsql.Testing;

namespace ViajantesTurismo.AppHost.Tests.Management.Security;

/// <summary>Aspire test application together with its PostgreSQL database lease, disposed together.</summary>
/// <param name="application">Running Aspire test application.</param>
/// <param name="database">Database lease owned by the application.</param>
internal sealed class SecurityPersistenceApplication(AspireTestApplication application, PostgreSqlTestDatabaseLease database) : IAsyncDisposable
{
    /// <summary>Returns the connection string of the named resource.</summary>
    public async Task<string> GetConnectionString(string name, CancellationToken ct) => await application.GetConnectionString(name, ct);

    /// <summary>Disposes the application and database lease.</summary>
    public async ValueTask DisposeAsync() => await TestCleanup.DisposeAll(null, application, database);
}
