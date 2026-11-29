ALTER TABLE disposition_history.entries ADD "IdempotencyKey" character varying(255);

ALTER TABLE disposition_history.entries ADD "IdempotencyScope" character varying(200);

ALTER TABLE disposition_history.entries ADD CONSTRAINT "CK_entries_IdempotencyPurgeNamed" CHECK ("Kind" <> 'IdempotencyEntryPurged' OR ("IdempotencyScope" IS NOT NULL AND "IdempotencyKey" IS NOT NULL));

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261129045727_AddDocumentIdempotencyPurgeHistory', '11.0.0');
