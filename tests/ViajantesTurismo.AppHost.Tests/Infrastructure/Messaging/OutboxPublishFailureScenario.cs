using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SharedKernel.IntegrationTesting;
using SharedKernel.MalwareScanning.ClamAv;
using SharedKernel.Messaging;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure.Messaging;

/// <summary>Runs the outbox relay that an application registers against a publisher that always fails.</summary>
internal static class OutboxPublishFailureScenario
{
    /// <summary>Relays one pending message and returns the publish error that the relay stored for it.</summary>
    /// <typeparam name="TContext">The context that owns the outbox.</typeparam>
    /// <param name="connectionString">The connection string of a test-owned database.</param>
    /// <param name="outboxTable">The qualified outbox table of the context.</param>
    /// <param name="exceptionMessage">The message of the exception that the publisher throws.</param>
    /// <param name="register">Registers the infrastructure of the application, including its relay.</param>
    /// <param name="ct">The cancellation token.</param>
    internal static async Task<string> ReadStoredError<TContext>(
        string connectionString,
        string outboxTable,
        string exceptionMessage,
        Action<HostApplicationBuilder> register,
        CancellationToken ct)
        where TContext : DbContext
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = connectionString,
            [$"ConnectionStrings:{ResourceNames.CatalogDatabase}"] = connectionString,
            [ClamAvMalwareScannerConfigurationKeys.DisabledConfigurationKey] = bool.TrueString,
        });
        builder.Services.AddSingleton(TimeProvider.System);
        register(builder);
        builder.Services.AddKeyedSingleton<IEventEnvelopePublisher>(typeof(TContext), new RecordingEventEnvelopePublisher { Failure = new InvalidOperationException(exceptionMessage) });
        await using var services = builder.Services.BuildServiceProvider();
        await Migrate<TContext>(services, ct);
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        var messageId = await InsertPendingMessage(dataSource, outboxTable, ct);
        var relay = services.GetServices<IHostedService>().ShouldHaveSingleItem(static service =>
            service.GetType().Name == "IntegrationEventOutboxRelayHostedService`1"
            && service.GetType().GenericTypeArguments.Contains(typeof(TContext)));
        await relay.StartAsync(ct);
        try
        {
            return await Eventually.Until(ct => ReadError(dataSource, outboxTable, messageId, ct), TimeSpan.FromSeconds(20), ct);
        }
        finally
        {
            await relay.StopAsync(CancellationToken.None);
        }
    }

    private static async Task Migrate<TContext>(ServiceProvider services, CancellationToken ct)
        where TContext : DbContext
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TContext>().Database.MigrateAsync(ct);
    }

    private static async Task<Guid> InsertPendingMessage(NpgsqlDataSource dataSource, string outboxTable, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        await using var command = dataSource.CreateCommand(
            $$"""
            INSERT INTO {{outboxTable}}
                ("Id", "EnqueuedAt", "PublishAttempts", "EnvelopeSpec", "EnvelopeSpecVersion", "EventId", "Source", "EventType",
                 "Payload", "PayloadEncoding")
            VALUES (@id, CURRENT_TIMESTAMP, 0, 'cloudevents', '1.0', @id::text, '/test', 'test.publish.failure', '{}', 'json')
            """);
        command.Parameters.AddWithValue("id", id);
        var affected = await command.ExecuteNonQueryAsync(ct);
        affected.ShouldBe(1);
        return id;
    }

    private static async Task<string?> ReadError(NpgsqlDataSource dataSource, string outboxTable, Guid id, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand($"""SELECT "LastPublishError" FROM {outboxTable} WHERE "Id" = @id""");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(ct) as string;
    }
}
