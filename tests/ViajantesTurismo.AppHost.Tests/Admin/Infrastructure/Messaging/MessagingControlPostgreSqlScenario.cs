using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

/// <summary>Sends messaging controls through the registered Admin pipeline to a migrated PostgreSQL database.</summary>
internal sealed class MessagingControlPostgreSqlScenario(IHost host, string connectionString) : IAsyncDisposable
{
    private PostgreSqlTestDatabaseLease? ownedDatabase;

    /// <summary>Gets the connection string of the database that this scenario issued and owns.</summary>
    internal string ConnectionString => connectionString;

    /// <summary>Gets the data source of the database that this scenario issued and owns.</summary>
    internal NpgsqlDataSource DataSource => OwnedDatabase.DataSource;

    private PostgreSqlTestDatabaseLease OwnedDatabase =>
        ownedDatabase ?? throw new InvalidOperationException("Only a scenario that issued its own database exposes it.");

    /// <summary>Starts from a new, migrated database that the scenario owns and drops.</summary>
    internal static async Task<MessagingControlPostgreSqlScenario> OnNewDatabase(AppHostPostgreSqlFixture fixture, CancellationToken ct)
    {
        var database = await fixture.CreateDatabase(ct);
        try
        {
            var scenario = await Create(database.ConnectionString, ct);
            scenario.ownedDatabase = database;
            return scenario;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    /// <summary>The authenticated operator subject recorded by every control in the scenario.</summary>
    internal const string ActorId = "operator-postgresql";

    /// <summary>The operator reason recorded by every control in the scenario.</summary>
    internal const string Reason = "PostgreSQL triage rehearsal";

    /// <summary>Builds the Admin application, mediator and infrastructure and migrates the test-owned database.</summary>
    internal static async Task<MessagingControlPostgreSqlScenario> Create(string connectionString, CancellationToken ct)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration[$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = connectionString;
        builder.AddApplication();
        builder.Services.AddMediator();
        builder.AddInfrastructure(addRuntimeBackgroundServices: false);
        var host = builder.Build();
        try
        {
            await host.Services.ApplyMigrations<AdminWriteDbContext>(ct);
            return new MessagingControlPostgreSqlScenario(host, connectionString);
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    /// <summary>Queues one Admin tour event for the workflow through the registered outbox and returns its event identifier.</summary>
    internal async Task<string> EnqueueOutbox(string name, Guid workflowCorrelationId, CancellationToken ct)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var clock = services.GetRequiredService<TimeProvider>();
        var integrationEvent = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(), clock.GetUtcNow(), Guid.CreateVersion7(), "PG-CONTROL", name);
        await services.GetRequiredService<IIntegrationEventOutbox>().Enqueue(integrationEvent, workflowCorrelationId, ct);
        _ = await services.GetRequiredService<AdminWriteDbContext>().SaveChangesAsync(ct);
        return integrationEvent.EventId.ToString();
    }

    /// <summary>Stores one Catalog transport delivery with an exact body, error and lifecycle state.</summary>
    internal async Task SeedCatalogDelivery(
        string eventId, string payload, Guid? workflowCorrelationId, bool poisoned, bool processed, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            INSERT INTO messaging.transport_messages
                ("Id", "ConsumerName", "ReceivedAt", "WorkflowCorrelationId", "ConsumeAttempts", "LastConsumeAttemptAt",
                 "EnvelopeSpec", "EnvelopeSpecVersion", "EventId", "Source", "EventType", "Payload", "PayloadEncoding",
                 "LastConsumeError", "PoisonedAt", "ProcessedAt")
            VALUES (@id, @consumer, CURRENT_TIMESTAMP - interval '10 minutes', @workflow, 5, CURRENT_TIMESTAMP - interval '1 minute',
                'cloudevents', '1.0', @eventId, '/admin', @eventType, @payload, 'Json', 'synthetic-stored-consume-error',
                CASE WHEN @poisoned THEN CURRENT_TIMESTAMP - interval '1 minute' END,
                CASE WHEN @processed THEN CURRENT_TIMESTAMP END)
            """);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("consumer", IntegrationEventConsumerNames.Catalog);
        command.Parameters.Add(new NpgsqlParameter<Guid?>("workflow", workflowCorrelationId));
        command.Parameters.AddWithValue("eventId", eventId);
        command.Parameters.AddWithValue("eventType", AdminTourCreatedIntegrationEvent.EventType);
        command.Parameters.AddWithValue("payload", payload);
        command.Parameters.AddWithValue("poisoned", poisoned);
        command.Parameters.AddWithValue("processed", processed);
        var inserted = await command.ExecuteNonQueryAsync(ct);
        inserted.ShouldBe(1);
    }

    /// <summary>Starting state: a Catalog delivery that failed terminally and has not been processed, with a small body.</summary>
    internal async Task SeedPoisonedCatalogDelivery(string eventId, CancellationToken ct) =>
        await SeedCatalogDelivery(eventId, """{"note":"requeue"}""", null, poisoned: true, processed: false, ct);

    /// <summary>Marks the Catalog delivery terminal again, as a renewed consume failure would.</summary>
    internal async Task PoisonCatalogDelivery(string eventId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            UPDATE messaging.transport_messages SET "PoisonedAt" = CURRENT_TIMESTAMP, "ConsumeAttempts" = 5
            WHERE "ConsumerName" = @consumer AND "EventId" = @eventId
            """);
        command.Parameters.AddWithValue("consumer", IntegrationEventConsumerNames.Catalog);
        command.Parameters.AddWithValue("eventId", eventId);
        var changed = await command.ExecuteNonQueryAsync(ct);
        changed.ShouldBe(1);
    }

    /// <summary>Makes PostgreSQL reject every audit insert for one event, so the audit write fails after the release statement.</summary>
    internal async Task RejectAuditFor(string eventId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var define = dataSource.CreateCommand($$"""
            CREATE FUNCTION operations.reject_test_audit() RETURNS trigger LANGUAGE plpgsql AS $test$
            BEGIN
                IF NEW."EventId" = '{{eventId.Replace("'", "''", StringComparison.Ordinal)}}' THEN
                    RAISE EXCEPTION 'test rejects the messaging control audit';
                END IF;
                RETURN NEW;
            END;
            $test$;
            CREATE TRIGGER reject_test_audit BEFORE INSERT ON operations.messaging_control_audit
                FOR EACH ROW EXECUTE FUNCTION operations.reject_test_audit();
            """);
        _ = await define.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Sends one confirmed control for the exact event through the registered command pipeline.</summary>
    internal async Task<Result<MessagingControlResult>> Apply(
        MessagingControlAction action, string eventId, Guid requestId, CancellationToken ct)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var input = new CreateMessagingControlDto { RequestId = requestId, Confirmed = true, Reason = Reason };
        return await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new ApplyMessagingControlCommand(action, eventId, input, ActorId), ct);
    }

    /// <summary>Reads the stored audit rows for one event in insertion order.</summary>
    internal async Task<IReadOnlyList<(Guid RequestId, string Action, string ActorId, string Reason)>> ReadAudits(
        string eventId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT "RequestId", "Action", "ActorId", "Reason" FROM operations.messaging_control_audit
            WHERE "EventId" = @eventId ORDER BY "OccurredAtUtc", "RequestId"
            """);
        command.Parameters.AddWithValue("eventId", eventId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<(Guid, string, string, string)>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }

        return rows;
    }

    /// <summary>Reads the audit table's column names in table order.</summary>
    internal async Task<string[]> ReadAuditColumns(CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT pg_catalog.array_agg(attribute.attname::text ORDER BY attribute.attnum)
            FROM pg_catalog.pg_attribute AS attribute
            WHERE attribute.attrelid = 'operations.messaging_control_audit'::pg_catalog.regclass
              AND attribute.attnum > 0 AND NOT attribute.attisdropped
            """);
        return (string[])(await command.ExecuteScalarAsync(ct)).ShouldNotBeNull();
    }

    /// <summary>Reads the stored outbox payload text for one event.</summary>
    internal async Task<string> ReadStoredOutboxPayload(string eventId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT "Payload" FROM messaging.outbox_messages WHERE "EventId" = @eventId
            """);
        command.Parameters.AddWithValue("eventId", eventId);
        return (string)(await command.ExecuteScalarAsync(ct)).ShouldNotBeNull();
    }

    /// <summary>Reads the Catalog delivery lifecycle columns that a release changes.</summary>
    internal async Task<(DateTimeOffset? PoisonedAt, int ConsumeAttempts, DateTimeOffset? ProcessedAt)> ReadDeliveryState(
        string eventId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT "PoisonedAt", "ConsumeAttempts", "ProcessedAt" FROM messaging.transport_messages
            WHERE "ConsumerName" = @consumer AND "EventId" = @eventId
            """);
        command.Parameters.AddWithValue("consumer", IntegrationEventConsumerNames.Catalog);
        command.Parameters.AddWithValue("eventId", eventId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        (await reader.ReadAsync(ct)).ShouldBeTrue();
        var poisonedAt = await reader.GetFieldValueAsync<DateTimeOffset?>(0, ct);
        var consumeAttempts = await reader.GetFieldValueAsync<int>(1, ct);
        var processedAt = await reader.GetFieldValueAsync<DateTimeOffset?>(2, ct);
        return (poisonedAt, consumeAttempts, processedAt);
    }

    /// <summary>Reads a Catalog delivery page through the registered application query.</summary>
    internal async Task<GetCatalogDeliveryPageDto> ReadCatalogDelivery(CatalogDeliveryRequest request, CancellationToken ct)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICatalogDeliveryQuery>().ReadCatalogDelivery(request, ct);
    }

    /// <summary>Reads an outbox page through the registered application query.</summary>
    internal async Task<GetOutboxDeliveryPageDto> ReadOutboxDelivery(OutboxDeliveryRequest request, CancellationToken ct)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxDeliveryQuery>().ReadOutboxDelivery(request, ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        host.Dispose();
        if (ownedDatabase is not null)
        {
            await ownedDatabase.DisposeAsync();
        }
    }
}
