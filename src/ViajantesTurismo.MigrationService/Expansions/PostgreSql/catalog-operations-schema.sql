ALTER TABLE "CatalogGalleryPlacementIntents" ADD "AcceptedAtUtc" timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261124085349_RecordCatalogGalleryAcceptanceTime', '11.0.0');

CREATE TABLE messaging.integration_event_inbox_duplicates (
    "Scope" character varying(200) NOT NULL,
    "Key" character varying(255) NOT NULL,
    "ConsumerName" character varying(200) NOT NULL,
    "EventId" uuid NOT NULL,
    "DuplicateCount" integer NOT NULL,
    "LastObservedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_integration_event_inbox_duplicates" PRIMARY KEY ("Scope", "Key"),
    CONSTRAINT "FK_integration_event_inbox_duplicates_idempotency_keys_Scope_K~" FOREIGN KEY ("Scope", "Key") REFERENCES messaging.idempotency_keys ("Scope", "Key") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_integration_event_inbox_duplicates_ConsumerName_EventId" ON messaging.integration_event_inbox_duplicates ("ConsumerName", "EventId");

CREATE INDEX "IX_integration_event_inbox_duplicates_ConsumerName_LastObserve~" ON messaging.integration_event_inbox_duplicates ("ConsumerName", "LastObservedAt" DESC, "EventId" DESC);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261124091141_ObserveCatalogCompletedInboxDuplicates', '11.0.0');
