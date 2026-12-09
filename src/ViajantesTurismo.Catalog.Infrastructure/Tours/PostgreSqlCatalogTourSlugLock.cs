using Npgsql;
using SharedKernel.Npgsql;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Serializes work on a tour slug with a PostgreSQL session advisory lock.</summary>
internal sealed class PostgreSqlCatalogTourSlugLock(NpgsqlDataSource dataSource) : ICatalogTourSlugLock
{
    /// <summary>Acquires the advisory lock for the slug and returns a lease that releases it on disposal.</summary>
    public async ValueTask<IAsyncDisposable> Acquire(string slug, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        return await PostgreSqlSessionAdvisoryLock.Acquire(dataSource, CreateLockKey(slug), ct).ConfigureAwait(false);
    }

    private static long CreateLockKey(string slug)
    {
        return PostgreSqlAdvisoryLockKey.FromUtf8Sha256BigEndian(slug);
    }

}
