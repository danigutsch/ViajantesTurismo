using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>
/// Builds read-only body lookups from the SharedKernel outbox and transport mappings in the Admin model.
/// SharedKernel keeps both message entities internal, so the statement takes every table and column name from EF metadata.
/// </summary>
internal static class MessagingBodySql
{
    /// <summary>The CLR name of the SharedKernel outbox message mapping.</summary>
    internal const string OutboxEntityName = "SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore.IntegrationEventOutboxMessage";

    /// <summary>The CLR name of the SharedKernel transport message mapping.</summary>
    internal const string TransportEntityName = "SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore.IntegrationEventTransportMessage";

    /// <summary>Creates the latest retained outbox body lookup; <c>{0}</c> is the event identifier.</summary>
    /// <param name="model">The Admin write model.</param>
    /// <returns>The parameterized SQL statement.</returns>
    internal static string CreateOutboxLookup(IModel model)
    {
        var (entity, table) = Resolve(model, OutboxEntityName);
        return $$"""
            SELECT {{Projection(entity, table)}}
            FROM {{Table(table)}}
            WHERE {{Column(entity, table, "EventId")}} = {0}
            ORDER BY {{Column(entity, table, "EnqueuedAt")}} DESC
            LIMIT 1
            """;
    }

    /// <summary>Creates the latest unfinished delivery body lookup; <c>{0}</c> is the consumer and <c>{1}</c> the event identifier.</summary>
    /// <param name="model">The Admin write model.</param>
    /// <returns>The parameterized SQL statement.</returns>
    internal static string CreateTransportLookup(IModel model)
    {
        var (entity, table) = Resolve(model, TransportEntityName);
        return $$"""
            SELECT {{Projection(entity, table)}}
            FROM {{Table(table)}}
            WHERE {{Column(entity, table, "ConsumerName")}} = {0}
              AND {{Column(entity, table, "EventId")}} = {1}
              AND {{Column(entity, table, "ProcessedAt")}} IS NULL
            ORDER BY {{Column(entity, table, "ReceivedAt")}} DESC
            LIMIT 1
            """;
    }

    private static (IEntityType Entity, StoreObjectIdentifier Table) Resolve(IModel model, string entityName)
    {
        ArgumentNullException.ThrowIfNull(model);
        var entity = model.FindEntityType(entityName)
            ?? throw new InvalidOperationException("The Admin model does not map the SharedKernel message storage.");
        var tableName = entity.GetTableName()
            ?? throw new InvalidOperationException("The SharedKernel message storage is not mapped to a table.");
        return (entity, StoreObjectIdentifier.Table(tableName, entity.GetSchema()));
    }

    private static string Projection(IEntityType entity, StoreObjectIdentifier table) => string.Join(", ",
        ((string[])["EventId", "EventType", "DataContentType", "PayloadEncoding", "Payload"])
            .Select(property => $"{Column(entity, table, property)} AS {Quote(property)}"));

    private static string Table(StoreObjectIdentifier table) =>
        table.Schema is { } schema ? $"{Quote(schema)}.{Quote(table.Name)}" : Quote(table.Name);

    private static string Column(IEntityType entity, StoreObjectIdentifier table, string propertyName)
    {
        var property = entity.FindProperty(propertyName)
            ?? throw new InvalidOperationException("The SharedKernel message storage lacks an expected column.");
        return Quote(property.GetColumnName(table)
            ?? throw new InvalidOperationException("The SharedKernel message property is not mapped to the table."));
    }

    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
