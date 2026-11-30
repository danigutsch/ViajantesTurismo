ALTER TABLE disposition_history.entries ADD "ContentSha256" character varying(64);

ALTER TABLE public."DocumentLineages" ADD "RegenerationRequiredRevisionId" uuid;

ALTER TABLE disposition_history.entries ADD CONSTRAINT "CK_entries_RevisionFinalizedNamed" CHECK ("Kind" <> 'RevisionFinalized' OR ("DocumentLineageId" IS NOT NULL AND "ContentSha256" IS NOT NULL AND "ReasonCode" IS NOT NULL));

INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261130021754_AddDocumentFinalizationHistory', '11.0.0');
