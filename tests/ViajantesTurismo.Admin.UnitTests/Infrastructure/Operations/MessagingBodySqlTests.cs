using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure.Operations;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MessagingBodySqlTests
{
    [Fact]
    public void The_outbox_body_lookup_reads_one_retained_message_from_the_mapped_columns()
    {
        // Arrange
        using var database = MessagingControlStoreScenario.CreateMappedModelContext();

        // Act
        var sql = MessagingBodySql.CreateOutboxLookup(database.Model);

        // Assert
        sql.ShouldBe("""
            SELECT "EventId" AS "EventId", "EventType" AS "EventType", "DataContentType" AS "DataContentType", "PayloadEncoding" AS "PayloadEncoding", "Payload" AS "Payload"
            FROM "messaging"."outbox_messages"
            WHERE "EventId" = {0}
            ORDER BY "EnqueuedAt" DESC
            LIMIT 1
            """);
    }

    [Fact]
    public void The_delivery_body_lookup_reads_only_an_unfinished_row_for_the_selected_consumer()
    {
        // Arrange
        using var database = MessagingControlStoreScenario.CreateMappedModelContext();

        // Act
        var sql = MessagingBodySql.CreateTransportLookup(database.Model);

        // Assert
        sql.ShouldBe("""
            SELECT "EventId" AS "EventId", "EventType" AS "EventType", "DataContentType" AS "DataContentType", "PayloadEncoding" AS "PayloadEncoding", "Payload" AS "Payload"
            FROM "messaging"."transport_messages"
            WHERE "ConsumerName" = {0}
              AND "EventId" = {1}
              AND "ProcessedAt" IS NULL
            ORDER BY "ReceivedAt" DESC
            LIMIT 1
            """);
    }

    [Fact]
    public void A_model_without_message_storage_is_rejected_before_any_statement_is_built()
    {
        // Arrange
        using var database = new Admin.Infrastructure.AdminWriteDbContext(
            new DbContextOptionsBuilder<Admin.Infrastructure.AdminWriteDbContext>()
                .UseNpgsql("Host=localhost;Database=admin-unmapped")
                .EnableServiceProviderCaching(false)
                .Options);

        // Act
        var outbox = () => MessagingBodySql.CreateOutboxLookup(database.Model);
        var transport = () => MessagingBodySql.CreateTransportLookup(database.Model);

        // Assert
        outbox.ShouldThrow<InvalidOperationException>();
        transport.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void The_control_audit_redacts_its_reason_when_logged()
    {
        // Arrange
        var audit = new MessagingControlAudit(Guid.CreateVersion7(), Admin.Application.Operations.MessagingControlAction.ReadOutboxBody,
            "event-1", "operator-1", "private reason", DateTimeOffset.UnixEpoch);

        // Act
        var text = audit.ToString();

        // Assert
        text.ShouldBe("MessagingControlAudit [redacted]");
    }
}
