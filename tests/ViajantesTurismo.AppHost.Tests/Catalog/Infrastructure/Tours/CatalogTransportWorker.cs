using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.MalwareScanning.ClamAv;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;
using ViajantesTurismo.Resources;
using PostgreSqlTestDatabaseLease = SharedKernel.Npgsql.Testing.PostgreSqlTestDatabaseLease;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Runs the Catalog transport consumer on one migrated test database, which also stands in for the Admin transport.</summary>
internal sealed class CatalogTransportWorker(IHost host, NpgsqlDataSource dataSource, BrandingWorkerReproductionClock clock) : IAsyncDisposable
{
    /// <summary>Starts the consumer.</summary>
    public static async Task<CatalogTransportWorker> Start(PostgreSqlTestDatabaseLease database, CancellationToken ct)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ResourceNames.CatalogDatabase}"] = database.ConnectionString,
            [$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = database.ConnectionString,
            [ClamAvMalwareScannerConfigurationKeys.DisabledConfigurationKey] = bool.TrueString
        });
        builder.AddCatalogInfrastructure(addOutboxRelay: false);
        builder.AddCatalogHostedIntegrationEventTransport();
        var clock = new BrandingWorkerReproductionClock(TimeProvider.System.GetUtcNow());
        builder.Services.AddSingleton<TimeProvider>(clock);
        var host = builder.Build();
        try
        {
            await host.StartAsync(ct);
            return new CatalogTransportWorker(host, database.DataSource, clock);
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    /// <summary>Puts an Admin tour retirement into the transport.</summary>
    public async Task Send(AdminTourRetiredIntegrationEvent retirement, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            INSERT INTO messaging.transport_messages
                ("Id", "ConsumerName", "ReceivedAt", "ConsumeAttempts", "EnvelopeSpec", "EnvelopeSpecVersion",
                 "EventId", "Source", "EventType", "EventVersion", "Time", "DataContentType", "Payload", "PayloadEncoding")
            VALUES
                (@id, 'catalog', @now, 0, 'cloudevents', '1.0',
                 @eventId, 'urn:viajantes:admin', @eventType, @eventVersion, @now, 'application/json', @payload, 'json')
            """);
        command.Parameters.AddWithValue("id", retirement.EventId);
        command.Parameters.AddWithValue("now", clock.GetUtcNow());
        command.Parameters.AddWithValue("eventId", retirement.EventId.ToString("N"));
        command.Parameters.AddWithValue("eventType", AdminTourRetiredIntegrationEvent.EventType);
        command.Parameters.AddWithValue("eventVersion", AdminTourRetiredIntegrationEvent.EventVersion);
        command.Parameters.AddWithValue("payload",
            JsonSerializer.Serialize(retirement, AdminIntegrationEventJsonContext.Default.AdminTourRetiredIntegrationEvent));
        _ = await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Waits until the consumer has handled the message or planned its next attempt.</summary>
    public async Task<CatalogTransportDelivery> WaitForAttempt(Guid eventId, int failedAttempts, CancellationToken ct)
    {
        using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        while (true)
        {
            var delivery = await Read(eventId, ct);
            if (delivery.Processed || delivery.FailedAttempts == failedAttempts)
            {
                return delivery;
            }

            _ = await poll.WaitForNextTickAsync(ct);
        }
    }

    /// <summary>Moves the clock of the consumer.</summary>
    public void AdvanceTo(DateTimeOffset time) => clock.AdvanceTo(time);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            await host.StopAsync(stop.Token);
        }
        finally
        {
            host.Dispose();
        }
    }

    private async Task<CatalogTransportDelivery> Read(Guid eventId, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT "ProcessedAt" IS NOT NULL, "ConsumeAttempts", "LastConsumeAttemptAt", "NextConsumeAttemptAt", "PoisonedAt" IS NOT NULL
            FROM messaging.transport_messages WHERE "Id" = @id
            """);
        command.Parameters.AddWithValue("id", eventId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        _ = await reader.ReadAsync(ct);
        return new CatalogTransportDelivery(
            reader.GetBoolean(0),
            reader.GetInt32(1),
            await reader.IsDBNullAsync(2, ct) ? null : await reader.GetFieldValueAsync<DateTimeOffset>(2, ct),
            await reader.IsDBNullAsync(3, ct) ? null : await reader.GetFieldValueAsync<DateTimeOffset>(3, ct),
            reader.GetBoolean(4));
    }
}
