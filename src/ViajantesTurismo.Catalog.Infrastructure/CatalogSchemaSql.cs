using Microsoft.EntityFrameworkCore.Migrations;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure;

/// <summary>
/// Holds the Catalog DDL that the EF Core model cannot express. <c>InitialCatalog</c> calls <see cref="Apply" /> at the end
/// of <c>Up</c> and <see cref="Revert" /> at the start of <c>Down</c>.
/// </summary>
internal static class CatalogSchemaSql
{
    /// <summary>The schema of the Catalog event store.</summary>
    internal const string EventSchema = "event_sourcing";

    /// <summary>The index that locates a committed Gallery outcome by stream and intent identity.</summary>
    internal const string OutcomeIndexName = "ix_catalog_events_gallery_intent_outcome";

    /// <summary>The index that locates a committed tour retirement by stream.</summary>
    internal const string RetirementIndexName = "ix_catalog_events_tour_retirement";

    /// <summary>The rule that an event breaks when it takes the public address of another tour.</summary>
    internal const string SlugAvailableRule = "CK_CatalogTourStreams_SlugAvailable";

    private const string BrandingPayloadSizeConstraint = "CK_transport_messages_branding_payload_size";
    private const string TransportTable = "transport_messages";

    // The tables that SharedKernel PostgreSqlEventSourcingSchema.Initialize creates. A hosted test compares this copy
    // with the provider output.
    private const string EventStore = $"""
        CREATE SCHEMA "{EventSchema}";

        CREATE TABLE "{EventSchema}".event_streams (
            stream_id text PRIMARY KEY,
            stream_revision bigint NOT NULL,
            created_at_utc timestamp with time zone NOT NULL,
            updated_at_utc timestamp with time zone NOT NULL
        );

        CREATE TABLE "{EventSchema}".events (
            position bigint GENERATED ALWAYS AS IDENTITY UNIQUE,
            event_id uuid PRIMARY KEY,
            stream_id text NOT NULL REFERENCES "{EventSchema}".event_streams(stream_id) ON DELETE RESTRICT,
            stream_revision bigint NOT NULL,
            event_type text NOT NULL,
            payload_json jsonb NOT NULL,
            recorded_at_utc timestamp with time zone NOT NULL,
            causation_event_id uuid,
            CONSTRAINT uq_events_stream_revision UNIQUE (stream_id, stream_revision)
        );

        CREATE TABLE "{EventSchema}".projection_checkpoints (
            projection_name text PRIMARY KEY,
            position bigint NOT NULL,
            updated_at_utc timestamp with time zone NOT NULL
        );
        """;

    // Gallery status reads locate a committed outcome or retirement without scanning the stream history.
    private const string GalleryStatusIndexes = $"""
        CREATE INDEX {OutcomeIndexName} ON "{EventSchema}".events USING btree
            (stream_id, ((payload_json ->> 'IntentId'::text)), ((payload_json ->> 'IntentSequence'::text)), stream_revision)
            INCLUDE (event_type, recorded_at_utc)
            WHERE (event_type = ANY (ARRAY['{CatalogEventSerializer.CatalogTourGalleryChangedEventType}'::text, '{CatalogEventSerializer.CatalogTourGalleryIntentRejectedEventType}'::text]));

        CREATE INDEX {RetirementIndexName} ON "{EventSchema}".events USING btree (stream_id, stream_revision)
            INCLUDE (recorded_at_utc)
            WHERE (event_type = '{CatalogEventSerializer.CatalogTourRetiredEventType}'::text);
        """;

    // The trigger runs in the transaction of the append. The unique index on the slug decides between two tours, and the
    // publication revision is the token of gallery edits that are allowed only for a draft. The event store reads a unique
    // violation as a revision conflict, so the slug rule has its own error.
    private const string TourStreamState = $"""
        CREATE FUNCTION public."RecordCatalogTourStream"()
        RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            IF NEW.event_type IN ('{CatalogEventSerializer.CatalogTourDraftCreatedEventType}', '{CatalogEventSerializer.CatalogTourPresentationChangedEventType}') THEN
                INSERT INTO public."{CatalogTourStreamEntity.TableName}" ("StreamId", "Slug", "PublicationRevision")
                VALUES (NEW.stream_id, COALESCE(NEW.payload_json ->> 'InitialSlug', NEW.payload_json ->> 'Slug'), 0)
                ON CONFLICT ("StreamId") DO UPDATE SET "Slug" = EXCLUDED."Slug";
            ELSE
                UPDATE public."{CatalogTourStreamEntity.TableName}" SET "PublicationRevision" = NEW.stream_revision WHERE "StreamId" = NEW.stream_id;
            END IF;

            RETURN NULL;
        EXCEPTION WHEN unique_violation THEN
            RAISE EXCEPTION USING ERRCODE = '23514', CONSTRAINT = '{SlugAvailableRule}', MESSAGE = 'Another tour has this slug.';
        END;
        $$;

        CREATE TRIGGER "TR_events_RecordCatalogTourStream"
        AFTER INSERT ON "{EventSchema}".events
        FOR EACH ROW
        WHEN (NEW.event_type IN (
            '{CatalogEventSerializer.CatalogTourDraftCreatedEventType}', '{CatalogEventSerializer.CatalogTourPresentationChangedEventType}',
            '{CatalogEventSerializer.CatalogTourPublishedEventType}', '{CatalogEventSerializer.CatalogTourUnpublishedEventType}',
            '{CatalogEventSerializer.CatalogTourRetiredEventType}'))
        EXECUTE FUNCTION public."RecordCatalogTourStream"();
        """;

    private const string DropEventStore = $"""
        DROP TABLE "{EventSchema}".projection_checkpoints;
        DROP TABLE "{EventSchema}".events;
        DROP TABLE "{EventSchema}".event_streams;
        DROP SCHEMA "{EventSchema}";
        DROP FUNCTION public."RecordCatalogTourStream"();
        """;

    /// <summary>Creates the Catalog objects outside the EF Core model after the model tables exist.</summary>
    /// <param name="migrationBuilder">The builder of the migration that creates the Catalog schema.</param>
    internal static void Apply(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(EventStore);
        migrationBuilder.Sql(GalleryStatusIndexes);
        migrationBuilder.Sql(TourStreamState);

        // The SharedKernel transport storage configures this table, which the Admin and Catalog consumers share.
        migrationBuilder.AddCheckConstraint(
            name: BrandingPayloadSizeConstraint,
            table: TransportTable,
            schema: DatabaseSchemas.Messaging,
            sql: """
                "ConsumerName" <> 'admin'
                OR "EventType" <> 'branding.settings.changed'
                OR octet_length("Payload") <= 65536
                """);
    }

    /// <summary>Drops the Catalog event store before EF drops the model tables.</summary>
    /// <param name="migrationBuilder">The builder of the migration that removes the Catalog schema.</param>
    internal static void Revert(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(DropEventStore);
    }
}
