using System.Diagnostics;
using System.Globalization;
using System.Text;
using Npgsql;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Processes;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Connects the explicit recovery rehearsal to its caller-owned PostgreSQL container.</summary>
internal sealed class CatalogRolloutArchiveFixture(string containerId, NpgsqlConnectionStringBuilder server)
{
    internal const int ArchiveLimitBytes = 4 * 1024 * 1024;
    private const string ImageId = "36e92b0342c51750d731d85ff4d759333d6827dd54f35e7039b5336b873d7168";
    private const string Loopback = "127.0.0.1";
    private const string LoopbackPortPrefix = Loopback + ":";

    /// <summary>Checks the explicit immutable container and resolves its single local control port.</summary>
    internal static async Task<CatalogRolloutArchiveFixture> Connect(CancellationToken ct)
    {
        var id = Environment.GetEnvironmentVariable("VT_TEST_CATALOG_ARCHIVE_CONTAINER") ?? string.Empty;
        var password = Environment.GetEnvironmentVariable("VT_TEST_CATALOG_ARCHIVE_PASSWORD") ?? string.Empty;
        var storageConfig = Environment.GetEnvironmentVariable("CONTAINERS_STORAGE_CONF") ?? string.Empty;
        if (id.Length != 64 || !id.All(char.IsAsciiHexDigitLower) || string.IsNullOrEmpty(password)
            || !Path.IsPathFullyQualified(storageConfig) || !File.Exists(storageConfig))
        {
            throw new InvalidOperationException("The private PostgreSQL container, its credentials, and its storage configuration are required.");
        }

        var image = await Inspect(["container", "inspect", "--format", "{{.Image}}", id], ct);
        if (image != ImageId && image != "sha256:" + ImageId)
        {
            throw new InvalidOperationException("The recovery container must use the reviewed PostgreSQL image.");
        }

        var address = await Inspect(["port", id, "5432/tcp"], ct);
        if (!address.StartsWith(LoopbackPortPrefix, StringComparison.Ordinal)
            || !ushort.TryParse(address.AsSpan(LoopbackPortPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || port == 0)
        {
            throw new InvalidOperationException("The recovery container must publish a single PostgreSQL loopback port.");
        }

        return new CatalogRolloutArchiveFixture(id, new NpgsqlConnectionStringBuilder
        {
            Host = Loopback,
            Port = port,
            Database = "postgres",
            Username = "postgres",
            Password = password,
            Pooling = false,
            SslMode = SslMode.Disable,
            Timeout = 5,
            CommandTimeout = 10,
        });
    }

    /// <summary>Creates the pool that owns the two unique databases in the verified rehearsal instance.</summary>
    internal PostgreSqlTestDatabasePool CreatePool() => new(server.ConnectionString);

    /// <summary>Creates a bounded native archive client inside the verified rehearsal instance.</summary>
    internal PostgreSqlTestArchiveClient CreateArchiveClient() => new(NativeCommand, ArchiveLimitBytes, TimeSpan.FromSeconds(20));

    /// <summary>Reconstructs the explicit database-level TEMP revocation on the empty lease before restore.</summary>
    internal static async Task RevokePublicTemporary(PostgreSqlTestDatabaseLease target, CancellationToken ct)
    {
        await using var connection = await target.DataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            DO $fixture$
            BEGIN
                EXECUTE pg_catalog.format('REVOKE TEMPORARY ON DATABASE %I FROM PUBLIC', current_database());
            END;
            $fixture$;
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Reads the predecessor's persisted projection and whether its recovered role can create objects.</summary>
    internal static async Task<(string Title, bool CanCreateTable, bool CanCreateTemporary)> ReadPublishedTour(
        string connectionString, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT "Title", has_schema_privilege(current_user, 'public', 'CREATE'),
                has_database_privilege(current_user, current_database(), 'TEMPORARY')
            FROM public."CatalogTourReadModels"
            WHERE "CatalogTourId" = '51c40197-bb22-41f1-b68f-646ef84a9892'
              AND "AdminTourId" = 'b99ec6e2-7a59-435f-8536-8e3d5ea2caf8'
              AND "Identifier" = 'fixture-tour' AND "Slug" = 'fixture-tour' AND "IsPublished";
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            throw new InvalidOperationException("The exact synthetic predecessor tour could not be read.");
        }

        return (reader.GetString(0), reader.GetBoolean(1), reader.GetBoolean(2));
    }

    /// <summary>Reads the table owner, EF history, governed journal size, and presence of a forward-added column.</summary>
    internal static async Task<(string Owner, string History, long AttemptCount, bool GalleryPosition)> ReadState(
        PostgreSqlTestDatabaseLease lease, CancellationToken ct)
    {
        await using var connection = await lease.DataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT pg_catalog.pg_get_userbyid(relowner),
                (SELECT string_agg("MigrationId", ',' ORDER BY "MigrationId") FROM public."__EFMigrationsHistory"),
                (SELECT count(*) FROM governed_migration_catalog.attempts),
                EXISTS (SELECT 1 FROM pg_catalog.pg_attribute
                    WHERE attrelid = rel.oid AND attname = 'GalleryPosition' AND NOT attisdropped)
            FROM pg_catalog.pg_class AS rel
            WHERE rel.oid = 'public."CatalogTourReadModels"'::regclass;
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            throw new InvalidOperationException("The synthetic Catalog schema evidence could not be read.");
        }

        return (reader.GetString(0), reader.GetString(1), reader.GetInt64(2), reader.GetBoolean(3));
    }

    private ProcessStartInfo NativeCommand(string tool, PostgreSqlTestDatabaseLease lease)
    {
        var settings = new NpgsqlConnectionStringBuilder(lease.ConnectionString);
        if (settings.Host != Loopback || settings.Port != server.Port || settings.Username != server.Username)
        {
            throw new InvalidOperationException("The native archive command requires a lease from the verified rehearsal instance.");
        }

        var command = Command(["exec", "-i", "--env", "PGUSER", "--env", "PGPASSWORD",
            "--env", "PGHOST=127.0.0.1", "--env", "PGPORT=5432", containerId, tool]);
        command.Environment["PGUSER"] = settings.Username;
        command.Environment["PGPASSWORD"] = settings.Password;
        return command;
    }

    private static async Task<string> Inspect(string[] arguments, CancellationToken ct)
    {
        var runner = new BoundedProcessRunner(TimeSpan.FromSeconds(5));
        var output = await runner.Capture(Command(arguments), ReadOnlyMemory<byte>.Empty, 4096, 4096, ct);
        if (output.ExitCode != 0)
        {
            throw new InvalidOperationException("The private PostgreSQL container could not be verified.");
        }

        return Encoding.UTF8.GetString(output.StandardOutput.Span).Trim();
    }

    private static ProcessStartInfo Command(string[] arguments)
    {
        var command = new ProcessStartInfo("/usr/bin/podman") { UseShellExecute = false };
        command.ArgumentList.Add("--remote=false");
        foreach (var argument in arguments)
        {
            command.ArgumentList.Add(argument);
        }

        return command;
    }
}
